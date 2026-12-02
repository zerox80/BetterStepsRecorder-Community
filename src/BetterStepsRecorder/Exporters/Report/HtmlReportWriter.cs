using System;
using System.IO;
using System.Text;

namespace BetterStepsRecorder.Exporters.Report
{
    /// <summary>
    /// Schreibt ein <see cref="ReportModel"/> als HTML-Seite. Die Screenshots werden als PNG-Dateien
    /// in einen Unterordner gelegt. Enthält Druck-CSS, damit der PDF-Export (und Strg+P im Browser)
    /// sauber auf A4-Seiten umbricht.
    /// </summary>
    public static class HtmlReportWriter
    {
        public static void Write(ReportModel model, string htmlFilePath, string imagesFolderName = "images")
        {
            if (model == null) throw new ArgumentNullException(nameof(model));

            string folderPath = Path.GetDirectoryName(Path.GetFullPath(htmlFilePath)) ?? ".";
            string imagesFolder = Path.Combine(folderPath, imagesFolderName);

            var html = new StringBuilder(64 * 1024);
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"de\">");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset=\"UTF-8\">");
            html.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            html.AppendLine($"    <title>{Encode(model.Title)}</title>");
            html.AppendLine("    <style>");
            html.AppendLine(Css);
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            // Kopfbereich
            html.AppendLine("    <div class=\"page-header\">");
            html.AppendLine($"        <h1>{Encode(model.Title)}</h1>");
            if (!string.IsNullOrEmpty(model.GeneratedText))
                html.AppendLine($"        <div class=\"meta\">{Encode(model.GeneratedText!)}</div>");

            if (model.Summary != null && model.Summary.Count > 0)
            {
                html.AppendLine("        <div class=\"summary-grid\">");
                foreach (var item in model.Summary)
                    html.AppendLine($"            <div class=\"summary-item\"><div class=\"label\">{Encode(item.Label)}</div><div class=\"value\">{Encode(item.Value)}</div></div>");
                html.AppendLine("        </div>");
                html.AppendLine("        <div class=\"progress-bar-wrap\"><div class=\"progress-bar-fill\"></div></div>");
            }
            html.AppendLine("    </div>");

            html.AppendLine("    <div class=\"container\">");
            foreach (var step in model.Steps)
            {
                html.AppendLine("        <div class=\"step-card\">");
                html.AppendLine("            <div class=\"step-header\">");
                html.AppendLine($"                <span class=\"step-badge\">{GermanText.Step} {step.Number}</span>");
                html.AppendLine("                <div class=\"step-header-text\">");
                html.AppendLine($"                    <div class=\"step-title\">{Encode(step.Text)}</div>");
                if (!string.IsNullOrEmpty(step.TimeText))
                {
                    string delta = string.IsNullOrEmpty(step.DeltaText)
                        ? string.Empty
                        : $" <span class=\"step-delta\">(+{Encode(step.DeltaText!)})</span>";
                    html.AppendLine($"                    <div class=\"step-time\">{Encode(step.TimeText!)}{delta}</div>");
                }
                html.AppendLine("                </div>");
                html.AppendLine("            </div>");

                if (step.Details.Count > 0)
                {
                    html.AppendLine("            <div class=\"step-details\">");
                    foreach (var d in step.Details)
                        html.AppendLine($"                <div class=\"detail-item\"><div class=\"detail-label\">{Encode(d.Label)}</div><div class=\"detail-value\">{Encode(d.Value)}</div></div>");
                    html.AppendLine("            </div>");
                }

                html.AppendLine("            <div class=\"step-body\">");
                string? imageFile = step.LoadImage != null ? SaveImage(step, imagesFolder) : null;
                if (imageFile != null)
                {
                    string src = $"{Uri.EscapeDataString(imagesFolderName)}/{Uri.EscapeDataString(imageFile)}";
                    html.AppendLine($"                <img src=\"{src}\" alt=\"Screenshot zu {GermanText.Step} {step.Number}\" onclick=\"openLb(this)\">");
                }
                else
                {
                    html.AppendLine($"                <span class=\"no-screenshot\">{Encode(GermanText.NoScreenshot)}</span>");
                }
                html.AppendLine("            </div>");
                html.AppendLine("        </div>");
            }
            html.AppendLine("    </div>");

            html.AppendLine("    <div id=\"lb-overlay\" onclick=\"closeLb()\"><img id=\"lb-img\" src=\"\" alt=\"\"></div>");
            html.AppendLine("    <div class=\"footer\">");
            html.AppendLine($"        {GermanText.GeneratedWith} <a href=\"{GermanText.ProjectUrl}\" target=\"_blank\">{GermanText.ProductName}</a>");
            html.AppendLine("    </div>");

            html.AppendLine("    <script>");
            html.AppendLine("        function openLb(img) { document.getElementById('lb-img').src = img.src; document.getElementById('lb-overlay').classList.add('active'); }");
            html.AppendLine("        function closeLb() { document.getElementById('lb-overlay').classList.remove('active'); }");
            html.AppendLine("        document.addEventListener('keydown', function(e) { if (e.key === 'Escape') closeLb(); });");
            html.AppendLine("    </script>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            using var writer = new StreamWriter(htmlFilePath, append: false, encoding: new UTF8Encoding(false));
            writer.Write(html);
        }

        /// <summary>Speichert den Screenshot eines Schritts und gibt den Dateinamen zurück (oder null).</summary>
        private static string? SaveImage(ReportStep step, string imagesFolder)
        {
            byte[]? png;
            try { png = step.LoadImage!(); }
            catch { return null; }
            if (!PngInfo.IsPng(png)) return null;

            Directory.CreateDirectory(imagesFolder);
            string baseName = string.IsNullOrWhiteSpace(step.ImageBaseName) ? $"step_{step.Number}" : step.ImageBaseName;
            string fileName = baseName + ".png";
            File.WriteAllBytes(Path.Combine(imagesFolder, fileName), png!);
            return fileName;
        }

        private static string Encode(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return ReportLayout.CleanXmlText(value).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private const string Css = @"
        *, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }
        body { font-family: 'Segoe UI', system-ui, Arial, sans-serif; background: #f0f2f5; color: #1a1a2e; min-height: 100vh; }
        .page-header { background: linear-gradient(135deg, #1a1a2e 0%, #16213e 60%, #0f3460 100%); color: #fff; padding: 48px 40px 40px; }
        .page-header h1 { font-size: 2rem; font-weight: 700; letter-spacing: -0.5px; margin-bottom: 8px; word-break: break-word; }
        .page-header .meta { font-size: 0.85rem; opacity: 0.65; }
        .summary-grid { display: flex; gap: 24px; margin-top: 20px; flex-wrap: wrap; }
        .summary-item { background: rgba(255,255,255,0.1); border-radius: 8px; padding: 12px 20px; min-width: 140px; }
        .summary-item .label { font-size: 0.72rem; text-transform: uppercase; letter-spacing: 0.8px; opacity: 0.6; margin-bottom: 4px; }
        .summary-item .value { font-size: 1.1rem; font-weight: 600; }
        .progress-bar-wrap { background: rgba(255,255,255,0.15); border-radius: 4px; height: 4px; margin-top: 24px; }
        .progress-bar-fill { background: #e94560; border-radius: 4px; height: 4px; width: 100%; }
        .container { max-width: 960px; margin: 0 auto; padding: 40px 20px 60px; }
        .step-card { background: #fff; border-radius: 12px; box-shadow: 0 2px 8px rgba(0,0,0,0.07), 0 1px 2px rgba(0,0,0,0.04); margin-bottom: 28px; overflow: hidden; transition: box-shadow 0.2s; }
        .step-card:hover { box-shadow: 0 8px 24px rgba(0,0,0,0.11), 0 2px 6px rgba(0,0,0,0.06); }
        .step-header { display: flex; align-items: flex-start; gap: 16px; padding: 20px 24px; border-bottom: 1px solid #f0f0f0; }
        .step-badge { background: #e94560; color: #fff; font-size: 0.72rem; font-weight: 700; letter-spacing: 0.5px; text-transform: uppercase; border-radius: 20px; padding: 4px 12px; white-space: nowrap; flex-shrink: 0; }
        .step-header-text { flex: 1; min-width: 0; }
        .step-title { font-size: 0.97rem; font-weight: 500; color: #1a1a2e; line-height: 1.45; white-space: pre-wrap; word-break: break-word; }
        .step-time { font-size: 0.78rem; color: #888; margin-top: 4px; }
        .step-delta { display: inline-block; background: #f0f2f5; border-radius: 10px; padding: 1px 8px; font-size: 0.72rem; color: #555; margin-left: 8px; }
        .step-details { display: grid; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); gap: 8px 20px; padding: 14px 24px; background: #f8f9fb; border-bottom: 1px solid #f0f0f0; font-size: 0.82rem; }
        .detail-item .detail-label { color: #999; font-size: 0.72rem; text-transform: uppercase; letter-spacing: 0.5px; margin-bottom: 2px; }
        .detail-item .detail-value { color: #1a1a2e; word-break: break-word; }
        .step-body { padding: 20px 24px; }
        .step-body img { width: 100%; height: auto; border-radius: 8px; border: 1px solid #e8e8e8; display: block; cursor: zoom-in; }
        .no-screenshot { color: #aaa; font-size: 0.85rem; font-style: italic; padding: 8px 0; }
        .footer { text-align: center; color: #aaa; font-size: 0.78rem; padding-bottom: 20px; }
        .footer a { color: #0f3460; text-decoration: none; }
        .footer a:hover { text-decoration: underline; }
        #lb-overlay { display:none; position:fixed; inset:0; background:rgba(0,0,0,0.85); z-index:9999; align-items:center; justify-content:center; cursor:zoom-out; }
        #lb-overlay.active { display:flex; }
        #lb-img { max-width:92vw; max-height:92vh; border-radius:6px; box-shadow:0 8px 40px rgba(0,0,0,0.6); }

        /* ── Druck / PDF (A4) ── */
        @page { size: A4; margin: 12mm 12mm 14mm 12mm; }
        @media print {
            * { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
            html, body { background: #fff; min-height: 0; }
            body { font-size: 12px; }
            .page-header { padding: 22px 26px 20px; border-radius: 10px; }
            .page-header h1 { font-size: 1.6rem; }
            .summary-grid { gap: 12px; margin-top: 14px; }
            .summary-item { padding: 8px 14px; min-width: 110px; }
            .progress-bar-wrap { margin-top: 16px; }
            .container { max-width: none; padding: 16px 0 0; }
            .step-card { box-shadow: none !important; border: 1px solid #e3e5ea; border-radius: 10px; margin-bottom: 14px; break-inside: avoid; page-break-inside: avoid; transition: none; }
            .step-header { padding: 12px 16px; break-after: avoid; page-break-after: avoid; }
            .step-details { padding: 10px 16px; }
            .step-body { padding: 12px 16px; }
            .step-body img { cursor: default; width: auto; max-width: 100%; max-height: 170mm; margin: 0 auto; }
            #lb-overlay { display: none !important; }
            .footer { padding: 6px 0 0; }
        }";
    }
}
