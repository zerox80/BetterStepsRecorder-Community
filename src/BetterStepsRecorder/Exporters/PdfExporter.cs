using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using BetterStepsRecorder.Exporters.Report;

namespace BetterStepsRecorder.Exporters
{
    /// <summary>
    /// PDF-Export im Stil des HTML-Exports (inkl. Screenshots).
    /// Der HTML-Bericht wird in einem temporären Ordner erzeugt und von Microsoft Edge
    /// (bzw. Google Chrome) unsichtbar im Hintergrund als A4-PDF gedruckt.
    /// Es gelten die Einstellungen des HTML-Exports.
    /// </summary>
    public class PdfExporter : ExporterBase
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(3);

        public override bool Export(string filePath)
        {
            string? browser = FindBrowserOrShowError();
            if (browser == null) return false;

            string workDir = CreateWorkDir();
            try
            {
                string htmlPath = WriteHtml(filePath, workDir);
                HtmlToPdf.Convert(browser, htmlPath, filePath, Timeout);
                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowPdfError(ex);
                return false;
            }
            finally
            {
                HtmlToPdf.TryDeleteDirectory(workDir);
            }
        }

        /// <summary>Wie <see cref="Export(string)"/>, blockiert aber die Oberfläche nicht.</summary>
        public async Task<bool> ExportAsync(string filePath)
        {
            string? browser = FindBrowserOrShowError();
            if (browser == null) return false;

            string workDir = CreateWorkDir();
            try
            {
                // Modell auf dem UI-Thread erstellen (Momentaufnahme der Schritte), Rest im Hintergrund
                string title = Path.GetFileNameWithoutExtension(filePath);
                ReportModel model = ReportModelFactory.Create(title, ReportOptions.From(BSRSettings.Current.ExportOptions.Html));
                string htmlPath = Path.Combine(workDir, "bericht.html");

                await Task.Run(() =>
                {
                    HtmlReportWriter.Write(model, htmlPath);
                    HtmlToPdf.Convert(browser, htmlPath, filePath, Timeout);
                });

                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowPdfError(ex);
                return false;
            }
            finally
            {
                string dir = workDir;
                _ = Task.Run(() => HtmlToPdf.TryDeleteDirectory(dir));
            }
        }

        private static string WriteHtml(string pdfPath, string workDir)
        {
            string title = Path.GetFileNameWithoutExtension(pdfPath);
            ReportModel model = ReportModelFactory.Create(title, ReportOptions.From(BSRSettings.Current.ExportOptions.Html));
            string htmlPath = Path.Combine(workDir, "bericht.html");
            HtmlReportWriter.Write(model, htmlPath);
            return htmlPath;
        }

        private static string CreateWorkDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "BSR_PDF_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string? FindBrowserOrShowError()
        {
            string? browser = HtmlToPdf.FindBrowser();
            if (browser == null)
            {
                MessageBox.Show(
                    "Für den PDF-Export wird Microsoft Edge oder Google Chrome benötigt, es wurde aber keiner der beiden gefunden.\n\n" +
                    AlternativeHint,
                    "PDF-Export nicht möglich", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return browser;
        }

        private void ShowPdfError(Exception ex)
        {
            MessageBox.Show(
                $"Fehler beim PDF-Export: {ex.Message}\n\n{AlternativeHint}",
                "Exportfehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private const string AlternativeHint =
            "Alternativen:\n" +
            "• Als HTML exportieren und im Browser mit Strg+P „Als PDF speichern“ wählen.\n" +
            "• Als ODT exportieren und in LibreOffice oder Word als PDF speichern.";
    }
}
