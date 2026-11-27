using System;
using System.IO;
using System.Text;

namespace BetterStepsRecorder.Exporters
{
    /// <summary>
    /// Exporter for Markdown files (GitHub-flavored markdown)
    /// </summary>
    public class MarkdownExporter : ExporterBase
    {
        private static string FormatDuration(TimeSpan ts) => GermanText.FormatDuration(ts);

        /// <summary>
        /// Exports the current steps recording to Markdown format
        /// </summary>
        /// <param name="filePath">The full path where the Markdown file should be saved</param>
        /// <returns>True if export was successful, false otherwise</returns>
        public override bool Export(string filePath)
        {
            var cfg = BSRSettings.Current.ExportOptions.Markdown;
            return Export(filePath, cfg);
        }

        /// <summary>
        /// Exports the current steps recording to Markdown format using the supplied settings
        /// </summary>
        public bool Export(string filePath, BSRSettings.MarkdownSettings cfg)
        {
            try
            {
                EnsureDirectoryExists(filePath);

                // Get the filename without extension to use as title and folder name
                string title = Path.GetFileNameWithoutExtension(filePath);
                string imagesFolderName = title.Replace(" ", "_") + "_images";

                // Create images folder with the same name as the .md file (with spaces replaced) + "_images"
                string folderPath = Path.GetDirectoryName(filePath);
                string imagesFolder = Path.Combine(folderPath, imagesFolderName);
                if (!Directory.Exists(imagesFolder))
                {
                    Directory.CreateDirectory(imagesFolder);
                }

                int totalSteps = Program._recordEvents.Count;
                string generated = GermanText.FormatDateTime(DateTime.Now);

                // Compute recording start/end/duration from event timestamps
                DateTime? recordingStart = totalSteps > 0 ? Program._recordEvents[0].CreationTime : (DateTime?)null;
                DateTime? recordingEnd = totalSteps > 0 ? Program._recordEvents[totalSteps - 1].CreationTime : (DateTime?)null;
                TimeSpan totalDuration = (recordingStart.HasValue && recordingEnd.HasValue)
                    ? recordingEnd.Value - recordingStart.Value
                    : TimeSpan.Zero;

                string startStr = recordingStart.HasValue ? GermanText.FormatDateTimeWithSeconds(recordingStart.Value) : "—";
                string endStr = recordingEnd?.ToString("HH:mm:ss") ?? "—";
                string durationStr = totalSteps > 1 ? FormatDuration(totalDuration) : "—";

                // Start building the Markdown content
                StringBuilder md = new StringBuilder();

                // Title
                md.AppendLine($"# {title}");
                md.AppendLine();

                // Generated date
                if (cfg.ShowGeneratedDate)
                {
                    md.AppendLine($"*Erstellt am {generated}*");
                    md.AppendLine();
                }

                // Summary section
                if (cfg.ShowSummary)
                {
                    md.AppendLine("## Zusammenfassung");
                    md.AppendLine();
                    md.AppendLine("| Eigenschaft | Wert |");
                    md.AppendLine("|----------|-------|");
                    md.AppendLine($"| Schritte | {totalSteps} |");
                    md.AppendLine($"| Beginn | {startStr} |");
                    md.AppendLine($"| Ende | {endStr} |");
                    md.AppendLine($"| Gesamtdauer | {durationStr} |");
                    md.AppendLine();
                }

                // Steps section
                md.AppendLine("## Schritte");
                md.AppendLine();

                // Add each step
                DateTime? prevTime = null;
                foreach (var recordEvent in Program._recordEvents)
                {
                    string stepText = recordEvent._StepText ?? string.Empty;

                    // Step header
                    md.AppendLine($"### Schritt {recordEvent.Step}");
                    md.AppendLine();
                    md.AppendLine($"**{stepText}**");
                    md.AppendLine();

                    // Timestamp
                    if (cfg.ShowStepTimestamps)
                    {
                        string timeStr;
                        if (prevTime.HasValue)
                        {
                            TimeSpan delta = recordEvent.CreationTime - prevTime.Value;
                            timeStr = $"⏱️ {prevTime.Value:HH:mm:ss} → {recordEvent.CreationTime:HH:mm:ss} (+{FormatDuration(delta)})";
                        }
                        else
                        {
                            timeStr = $"⏱️ {recordEvent.CreationTime:HH:mm:ss}";
                        }
                        md.AppendLine(timeStr);
                        md.AppendLine();
                    }
                    prevTime = recordEvent.CreationTime;

                    // Detail table - only rendered when at least one detail option is on
                    if (!cfg.IsDetailTableEmpty)
                    {
                        md.AppendLine("| Detail | Wert |");
                        md.AppendLine("|--------|-------|");
                        if (cfg.ShowAction && !string.IsNullOrWhiteSpace(recordEvent.EventType))
                            md.AppendLine($"| Aktion | {GermanText.ActionName(recordEvent.EventType)} |");
                        if (cfg.ShowApplication && !string.IsNullOrWhiteSpace(recordEvent.ApplicationName))
                            md.AppendLine($"| Anwendung | {recordEvent.ApplicationName} |");
                        if (cfg.ShowWindow && !string.IsNullOrWhiteSpace(recordEvent.WindowTitle))
                            md.AppendLine($"| Fenster | {recordEvent.WindowTitle} |");
                        if (cfg.ShowElement && !string.IsNullOrWhiteSpace(recordEvent.ElementName))
                            md.AppendLine($"| Element | {recordEvent.ElementName} |");
                        if (cfg.ShowElementType && !string.IsNullOrWhiteSpace(recordEvent.ElementType))
                            md.AppendLine($"| Elementtyp | {GermanText.ControlTypeName(recordEvent.ElementType)} |");
                        if (cfg.ShowMousePosition && (recordEvent.MouseCoordinates.X != 0 || recordEvent.MouseCoordinates.Y != 0))
                            md.AppendLine($"| Mausposition | {recordEvent.MouseCoordinates.X}, {recordEvent.MouseCoordinates.Y} |");
                        md.AppendLine();
                    }

                    // Screenshot
                    if (recordEvent.HasScreenshot)
                    {
                        string imageFileName = $"step_{recordEvent.Step}_{recordEvent.ShortId}.png";
                        string imageFilePath = Path.Combine(imagesFolder, imageFileName);

                        if (SaveImageFromEvent(recordEvent, imageFilePath))
                        {
                            md.AppendLine($"![Screenshot Schritt {recordEvent.Step}]({imagesFolderName}/{imageFileName})");
                            md.AppendLine();
                        }
                    }
                    else
                    {
                        md.AppendLine("*Für diesen Schritt wurde kein Screenshot aufgenommen.*");
                        md.AppendLine();
                    }

                    // Add horizontal rule between steps (except after the last step)
                    if (recordEvent.Step < totalSteps)
                    {
                        md.AppendLine("---");
                        md.AppendLine();
                    }
                }

                // Footer
                md.AppendLine();
                md.AppendLine("---");
                md.AppendLine();
                md.AppendLine("*Erstellt mit [Better Steps Recorder](https://github.com/Mentaleak/BetterStepsRecorder)*");

                // Write the Markdown file
                using (var writer = new StreamWriter(filePath, append: false, encoding: Encoding.UTF8))
                {
                    writer.Write(md);
                }

                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowExportError("Fehler beim Markdown-Export", ex);
                return false;
            }
        }
    }
}
