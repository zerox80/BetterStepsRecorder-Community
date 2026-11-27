using System;
using System.IO;
using BetterStepsRecorder.Exporters.Report;

namespace BetterStepsRecorder.Exporters
{
    /// <summary>
    /// Exporter für OpenDocument-Text (.odt) mit eingebetteten Screenshots.
    /// Die Datei lässt sich in LibreOffice und Word öffnen und dort z. B. als PDF speichern.
    /// </summary>
    public class OdtExporter : ExporterBase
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
                OdtReportWriter.Write(model, filePath);

                ShowExportSuccess(filePath);
                return true;
            }
            catch (Exception ex)
            {
                ShowExportError("Fehler beim ODT-Export", ex);
                return false;
            }
        }
    }
}
