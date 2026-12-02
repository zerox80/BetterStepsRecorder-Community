using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using BetterStepsRecorder.Exporters;
using BetterStepsRecorder.UI.Dialogs.Obsidian;

namespace BetterStepsRecorder.UI.Dialogs
{
    /// <summary>
    /// Stellt die Dialoge für alle Exportformate bereit
    /// </summary>
    public static class ExportDialogs
    {
        // Import required Windows API functions for folder dialog customization
        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, UInt32 Msg, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// Zeigt einen "Speichern unter"-Dialog für das angegebene Format.
        /// </summary>
        /// <returns>Den gewählten Pfad oder null bei Abbruch</returns>
        private static string? ShowSaveDialog(string filter, string title, string extension, string defaultFileName)
        {
            using (SaveFileDialog saveDialog = new SaveFileDialog())
            {
                saveDialog.Filter = filter;
                saveDialog.Title = title;
                saveDialog.DefaultExt = extension;
                saveDialog.AddExtension = true;
                saveDialog.FileName = $"{defaultFileName}.{extension}";

                if (saveDialog.ShowDialog() == DialogResult.OK)
                {
                    return saveDialog.FileName;
                }
                return null;
            }
        }

        public static string? ShowRtfSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("Rich Text Format (*.rtf)|*.rtf", "Schritte als RTF speichern", "rtf", defaultFileName);

        public static string? ShowHtmlSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("HTML-Dateien (*.html)|*.html", "Schritte als HTML speichern", "html", defaultFileName);

        public static string? ShowPdfSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("PDF-Dokument (*.pdf)|*.pdf", "Schritte als PDF speichern", "pdf", defaultFileName);

        public static string? ShowDocxSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("Word-Dokument (*.docx)|*.docx", "Schritte als Word-Dokument speichern", "docx", defaultFileName);

        public static string? ShowMarkdownSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("Markdown-Dateien (*.md)|*.md", "Schritte als Markdown speichern", "md", defaultFileName);

        public static string? ShowOdtSaveDialog(string defaultFileName = GermanText.DefaultDocumentName) =>
            ShowSaveDialog("OpenDocument-Text (*.odt)|*.odt", "Schritte als ODT speichern", "odt", defaultFileName);

        /// <summary>
        /// Zeigt einen Dialog zur Auswahl eines Obsidian-Vaults
        /// </summary>
        /// <returns>Den gewählten Vault-Pfad oder null bei Abbruch</returns>
        public static string? SelectObsidianVault()
        {
            using (FolderBrowserDialog folderDialog = new FolderBrowserDialog())
            {
                folderDialog.Description = "Obsidian-Vault-Ordner auswählen";
                folderDialog.UseDescriptionForTitle = true;
                folderDialog.ShowNewFolderButton = false;

                if (folderDialog.ShowDialog() == DialogResult.OK)
                {
                    string vaultPath = folderDialog.SelectedPath;

                    // Prüfen, ob es sich um einen Obsidian-Vault handelt
                    if (!Directory.Exists(Path.Combine(vaultPath, ".obsidian")))
                    {
                        MessageBox.Show("Der gewählte Ordner ist kein gültiger Obsidian-Vault. Bitte einen Ordner wählen, der ein .obsidian-Verzeichnis enthält.",
                            "Ungültiger Obsidian-Vault", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return null;
                    }

                    return vaultPath;
                }
                return null;
            }
        }

        /// <summary>
        /// Zeigt einen Dialog zur Auswahl eines Unterordners im Obsidian-Vault
        /// (Navigation ist auf den Vault beschränkt)
        /// </summary>
        /// <param name="vaultPath">Stammverzeichnis des Obsidian-Vaults</param>
        /// <returns>Den Unterordner relativ zum Vault oder einen leeren String für das Stammverzeichnis</returns>
        public static string SelectSubfolder(string vaultPath)
        {
            using (ObsidianExporterRestrictedFolderBrowser restrictedBrowser = new ObsidianExporterRestrictedFolderBrowser(vaultPath))
            {
                if (restrictedBrowser.ShowDialog() == DialogResult.OK)
                {
                    string selectedPath = restrictedBrowser.SelectedPath;
                    if (selectedPath.StartsWith(vaultPath))
                    {
                        string relativePath = selectedPath.Substring(vaultPath.Length).TrimStart(Path.DirectorySeparatorChar);
                        return relativePath;
                    }
                }
                return "";
            }
        }

        /// <summary>
        /// Fragt den Benutzer nach einem Dateinamen
        /// </summary>
        public static string PromptForFileName(string defaultName = "BSR-Export")
        {
            return FileNamePrompt.PromptForFileName(defaultName);
        }

        /// <summary>
        /// Kompletter Obsidian-Export inkl. aller Dialoge
        /// </summary>
        public static bool HandleObsidianExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? vaultPath = SelectObsidianVault();
            if (string.IsNullOrEmpty(vaultPath))
                return false;

            string subfolderPath = SelectSubfolder(vaultPath);

            string fileName = PromptForFileName(defaultFileName);
            if (string.IsNullOrEmpty(fileName))
                return false;

            ObsidianExporter exporter = new ObsidianExporter();
            return exporter.ExportToObsidianVault(vaultPath, fileName, subfolderPath);
        }

        /// <summary>
        /// Kompletter HTML-Export inkl. Dialog; öffnet die Datei anschließend im Browser
        /// </summary>
        public static bool HandleHtmlExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowHtmlSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            HtmlExporter exporter = new HtmlExporter();
            bool success = exporter.Export(filePath);
            if (success)
            {
                OpenFile(filePath);
            }
            return success;
        }

        /// <summary>
        /// Kompletter PDF-Export (im Stil des HTML-Exports) inkl. Dialog; öffnet das PDF anschließend.
        /// Läuft im Hintergrund, damit die Oberfläche nicht einfriert.
        /// </summary>
        public static async Task<bool> HandlePdfExportAsync(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowPdfSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            bool previousWaitCursor = Application.UseWaitCursor;
            try
            {
                Application.UseWaitCursor = true;
                if (StatusManager.IsInitialized)
                    StatusManager.ShowMessage("PDF wird erstellt …");

                PdfExporter exporter = new PdfExporter();
                bool success = await exporter.ExportAsync(filePath);
                if (success)
                {
                    OpenFile(filePath);
                }
                return success;
            }
            finally
            {
                Application.UseWaitCursor = previousWaitCursor;
            }
        }

        /// <summary>
        /// Kompletter Word-Export (DOCX) inkl. Dialog
        /// </summary>
        public static bool HandleDocxExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowDocxSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            DocxExporter exporter = new DocxExporter();
            return exporter.Export(filePath);
        }

        /// <summary>
        /// Kompletter RTF-Export inkl. Dialog
        /// </summary>
        public static bool HandleRtfExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowRtfSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            RtfExporter exporter = new RtfExporter();
            return exporter.Export(filePath);
        }

        /// <summary>
        /// Kompletter ODT-Export inkl. Dialog
        /// </summary>
        public static bool HandleOdtExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowOdtSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            OdtExporter exporter = new OdtExporter();
            return exporter.Export(filePath);
        }

        /// <summary>
        /// Kompletter Markdown-Export inkl. Dialog; öffnet die Datei anschließend
        /// </summary>
        public static bool HandleMarkdownExport(string defaultFileName = GermanText.DefaultDocumentName)
        {
            string? filePath = ShowMarkdownSaveDialog(defaultFileName);
            if (string.IsNullOrEmpty(filePath))
                return false;

            MarkdownExporter exporter = new MarkdownExporter();
            bool success = exporter.Export(filePath);
            if (success)
            {
                OpenFile(filePath);
            }
            return success;
        }

        private static void OpenFile(string filePath)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(filePath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                // Kein Programm für diesen Dateityp → Export war trotzdem erfolgreich
                if (StatusManager.IsInitialized)
                    StatusManager.ShowMessage($"Export gespeichert, konnte aber nicht geöffnet werden: {ex.Message}", true);
            }
        }
    }
}
