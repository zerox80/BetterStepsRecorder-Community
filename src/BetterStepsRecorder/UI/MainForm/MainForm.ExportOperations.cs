using System;
using System.IO;
using System.Windows.Forms;
using BetterStepsRecorder.Exporters;
using BetterStepsRecorder.UI.Dialogs;

namespace BetterStepsRecorder
{
    public partial class MainForm
    {
        /// <summary>
        /// Gets the default filename for exports based on the current BSR file
        /// </summary>
        /// <returns>The filename without extension</returns>
        private string GetDefaultExportFileName()
        {
            if (Program.zip != null && !string.IsNullOrEmpty(Program.zip.ZipFilePath))
            {
                // Extract the filename without extension
                string fileName = Path.GetFileNameWithoutExtension(Program.zip.ZipFilePath);
                return fileName;
            }
            
            // Standardname, wenn keine Datei geladen ist
            return GermanText.DefaultDocumentName;
        }

        /// <summary>
        /// Handles the main export menu item click (defaults to RTF export)
        /// </summary>
        private void exportToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new RtfExporter class through the ExportDialogs helper
            ExportDialogs.HandleRtfExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Handles export to RTF format
        /// </summary>
        private void exportToRtfToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new RtfExporter class through the ExportDialogs helper with default filename
            ExportDialogs.HandleRtfExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Handles export to HTML format
        /// </summary>
        private void exportToHtmlToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new HtmlExporter class through the ExportDialogs helper with default filename
            ExportDialogs.HandleHtmlExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Export als PDF (im Stil des HTML-Exports, inkl. Screenshots)
        /// </summary>
        private async void exportToPdfToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            exportToPdfToolStripMenuItem.Enabled = false;
            try
            {
                await ExportDialogs.HandlePdfExportAsync(GetDefaultExportFileName());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fehler beim PDF-Export: {ex.Message}", "Exportfehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                exportToPdfToolStripMenuItem.Enabled = true;
            }
        }

        /// <summary>
        /// Export als Word-Dokument (DOCX, inkl. Screenshots)
        /// </summary>
        private void exportToDocxToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            ExportDialogs.HandleDocxExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Handles export to ODT (OpenDocument Text) format
        /// </summary>
        private void exportToOdtToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new OdtExporter class through the ExportDialogs helper with default filename
            ExportDialogs.HandleOdtExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Handles export to Obsidian vault format
        /// </summary>
        private void exportToObsidianVaultToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new ObsidianExporter class through the ExportDialogs helper with default filename
            ExportDialogs.HandleObsidianExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Handles export to Markdown format
        /// </summary>
        private void exportToMarkdownToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Program.SaveRecordEvents();
            // Use the new MarkdownExporter class through the ExportDialogs helper with default filename
            ExportDialogs.HandleMarkdownExport(GetDefaultExportFileName());
        }

        /// <summary>
        /// Enables or disables the export menu items based on whether there are items to export
        /// </summary>
        private void EnableDisable_exportToolStripMenuItem()
        {
            if (Listbox_Events.Items.Count > 0)
            {
                exportToolStripMenuItem.Enabled = true;
                toolStripMenuItem1_SaveAs.Enabled = true;
            }
            else
            {
                exportToolStripMenuItem.Enabled = false;
                toolStripMenuItem1_SaveAs.Enabled = false;
            }
        }
    }
}