using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace BetterStepsRecorder.Exporters.Report
{
    /// <summary>Welche Angaben in den Export übernommen werden.</summary>
    public sealed class ReportOptions
    {
        public bool ShowSummary { get; set; } = true;
        public bool ShowGeneratedDate { get; set; } = true;
        public bool ShowStepTimestamps { get; set; }
        public bool ShowAction { get; set; }
        public bool ShowApplication { get; set; }
        public bool ShowWindow { get; set; }
        public bool ShowElement { get; set; }
        public bool ShowElementType { get; set; }
        public bool ShowMousePosition { get; set; }

        public static ReportOptions From(BSRSettings.HtmlSettings s) => new ReportOptions
        {
            ShowSummary = s.ShowSummary,
            ShowGeneratedDate = s.ShowGeneratedDate,
            ShowStepTimestamps = s.ShowStepTimestamps,
            ShowAction = s.ShowAction,
            ShowApplication = s.ShowApplication,
            ShowWindow = s.ShowWindow,
            ShowElement = s.ShowElement,
            ShowElementType = s.ShowElementType,
            ShowMousePosition = s.ShowMousePosition,
        };

        public static ReportOptions From(BSRSettings.OdtSettings s) => new ReportOptions
        {
            ShowSummary = s.ShowSummary,
            ShowGeneratedDate = s.ShowGeneratedDate,
            ShowStepTimestamps = s.ShowStepTimestamps,
            ShowAction = s.ShowAction,
            ShowApplication = s.ShowApplication,
            ShowWindow = s.ShowWindow,
            ShowElement = s.ShowElement,
            ShowElementType = s.ShowElementType,
            ShowMousePosition = s.ShowMousePosition,
        };
    }

    /// <summary>Erzeugt aus den aufgezeichneten Schritten ein <see cref="ReportModel"/>.</summary>
    public static class ReportModelFactory
    {
        public static ReportModel Create(string title, ReportOptions options)
        {
            List<RecordEvent> events = Program._recordEvents.ToList();
            var model = new ReportModel
            {
                Title = string.IsNullOrWhiteSpace(title) ? GermanText.DefaultDocumentName : title,
                GeneratedText = options.ShowGeneratedDate ? GermanText.GeneratedOn(DateTime.Now) : null,
            };

            if (options.ShowSummary)
            {
                int total = events.Count;
                DateTime? start = total > 0 ? events[0].CreationTime : null;
                DateTime? end = total > 0 ? events[total - 1].CreationTime : null;
                string duration = total > 1 && start.HasValue && end.HasValue
                    ? GermanText.FormatDuration(end.Value - start.Value)
                    : "—";

                model.Summary = new List<ReportDetail>
                {
                    new ReportDetail(GermanText.Steps, total.ToString()),
                    new ReportDetail(GermanText.Started, start.HasValue ? GermanText.FormatDateTimeWithSeconds(start.Value) : "—"),
                    new ReportDetail(GermanText.Finished, end.HasValue ? GermanText.FormatTime(end.Value) : "—"),
                    new ReportDetail(GermanText.Duration, duration),
                };
            }

            DateTime? prevTime = null;
            foreach (var ev in events)
            {
                var step = new ReportStep
                {
                    Number = ev.Step,
                    Text = ev._StepText ?? string.Empty,
                    ImageBaseName = $"step_{ev.Step}_{ev.ShortId}",
                };

                if (options.ShowStepTimestamps)
                {
                    if (prevTime.HasValue)
                    {
                        step.TimeText = $"{GermanText.FormatTime(prevTime.Value)} → {GermanText.FormatTime(ev.CreationTime)}";
                        step.DeltaText = GermanText.FormatDuration(ev.CreationTime - prevTime.Value);
                    }
                    else
                    {
                        step.TimeText = GermanText.FormatTime(ev.CreationTime);
                    }
                }
                prevTime = ev.CreationTime;

                AddDetail(step, options.ShowAction, GermanText.Action, GermanText.ActionName(ev.EventType));
                AddDetail(step, options.ShowApplication, GermanText.Application, ev.ApplicationName);
                AddDetail(step, options.ShowWindow, GermanText.Window, ev.WindowTitle);
                AddDetail(step, options.ShowElement, GermanText.Element, ev.ElementName);
                AddDetail(step, options.ShowElementType, GermanText.ElementType, GermanText.ControlTypeName(ev.ElementType));
                if (options.ShowMousePosition && (ev.MouseCoordinates.X != 0 || ev.MouseCoordinates.Y != 0))
                    AddDetail(step, true, GermanText.MousePosition, $"{ev.MouseCoordinates.X}, {ev.MouseCoordinates.Y}");

                if (ev.HasScreenshot)
                {
                    RecordEvent captured = ev;
                    step.LoadImage = () => LoadPng(captured);
                }

                model.Steps.Add(step);
            }

            return model;
        }

        private static void AddDetail(ReportStep step, bool enabled, string label, string? value)
        {
            if (enabled && !string.IsNullOrWhiteSpace(value))
                step.Details.Add(new ReportDetail(label, value));
        }

        /// <summary>Liefert den Screenshot als PNG. Andere Bildformate werden nach PNG umgewandelt.</summary>
        private static byte[]? LoadPng(RecordEvent ev)
        {
            byte[]? bytes = Program.GetScreenshotBytes(ev);
            if (bytes == null || PngInfo.IsPng(bytes)) return bytes;

            try
            {
                using var input = new MemoryStream(bytes);
                using var image = Image.FromStream(input);
                using var output = new MemoryStream();
                image.Save(output, ImageFormat.Png);
                return output.ToArray();
            }
            catch
            {
                return null;
            }
        }
    }
}
