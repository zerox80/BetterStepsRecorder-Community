using System;
using System.IO;
using BetterStepsRecorder.Exporters.Report;

namespace BetterStepsRecorder.Exporters
{
    /// <summary>
    /// Exporter für HTML-Dateien (Screenshots landen im Unterordner "images").
    /// </summary>
    public class HtmlExporter : ExporterBase
    {
        public override bool Export(string filePath)
        {
            return Export(filePath, BSRSettings.Current.ExportOptions.Html);
        }

        public bool Export(string filePath, BSRSettings.HtmlSettings cfg)
        {
            try
            {
                EnsureDirectoryExists(filePath);
                string title = Path.GetFileNameWithoutExtension(filePath);
                ReportModel model = ReportModelFactory.Create(title, ReportOptions.From(cfg));
                HtmlReportWriter.Write(model, filePath);

                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowExportError("Fehler beim HTML-Export", ex);
                return false;
            }
        }
    }
}
