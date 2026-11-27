using System;
using System.IO;
using BetterStepsRecorder.Exporters.Report;

namespace BetterStepsRecorder.Exporters
{
    /// <summary>
    /// Exporter für Word-Dokumente (.docx) mit eingebetteten Screenshots.
    /// Verwendet dieselben Einstellungen wie der ODT-Export.
    /// </summary>
    public class DocxExporter : ExporterBase
    {
        public override bool Export(string filePath)
        {
            return Export(filePath, BSRSettings.Current.ExportOptions.Odt);
        }

        public bool Export(string filePath, BSRSettings.OdtSettings cfg)
        {
            try
            {
                EnsureDirectoryExists(filePath);
                string title = Path.GetFileNameWithoutExtension(filePath);
                ReportModel model = ReportModelFactory.Create(title, ReportOptions.From(cfg));
                DocxReportWriter.Write(model, filePath);

                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowExportError("Fehler beim Word-Export (DOCX)", ex);
                return false;
            }
        }
    }
}
