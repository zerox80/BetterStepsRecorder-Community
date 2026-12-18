using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace BetterStepsRecorder.Exporters.Report
{
    /// <summary>
    /// Schreibt ein <see cref="ReportModel"/> als Word-Dokument (.docx, Office Open XML) inkl. eingebetteter Screenshots.
    /// Kommt ohne zusätzliche Bibliotheken aus; öffnet sich in Word, LibreOffice und Google Docs.
    /// </summary>
    public static class DocxReportWriter
    {
        private const string NsW = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string NsWp = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        private const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private const string NsPic = "http://schemas.openxmlformats.org/drawingml/2006/picture";
        private const string NsPkgRels = "http://schemas.openxmlformats.org/package/2006/relationships";
        private const string NsContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";

        private const string RelOfficeDocument = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument";
        private const string RelCoreProps = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties";
        private const string RelExtendedProps = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties";
        private const string RelStyles = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles";
        private const string RelSettings = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings";
        private const string RelImage = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image";
        private const string RelHyperlink = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink";

        private const long EmuPerCm = 360000;
        private const int TwipsPerCm = 567;

        // A4 im Hochformat (Word-Standardmaße in Twips: 21 × 29,7 cm)
        private const int PageWidthTwips = 11906;
        private const int PageHeightTwips = 16838;

        // Farben wie im HTML-Export
        private const string ColorDark = "1A1A2E";
        private const string ColorAccent = "E94560";
        private const string ColorBorder = "D9D9D9";
        private const string ColorLabelBg = "F0F2F5";

        private static readonly XmlWriterSettings XmlSettings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = false,
            CloseOutput = false,
        };

        private sealed class EmbeddedImage
        {
            public string RelId = string.Empty;
            public string FileName = string.Empty;
            public long Cx;
            public long Cy;
        }

        public static void Write(ReportModel model, string filePath)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));

            string tempPath = filePath + ".tmp";
            if (File.Exists(tempPath)) File.Delete(tempPath);

            try
            {
                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, entryNameEncoding: Encoding.UTF8))
                {
                    // Bilder einzeln laden und direkt ins Paket schreiben
                    var images = new Dictionary<ReportStep, EmbeddedImage>();
                    int imageIndex = 0;
                    foreach (var step in model.Steps)
                    {
                        if (step.LoadImage == null) continue;
                        byte[]? png;
                        try { png = step.LoadImage(); }
                        catch { png = null; }
                        if (!PngInfo.TryGetSize(png, out int pxW, out int pxH)) continue;

                        imageIndex++;
                        string fileName = $"{ReportLayout.SafeFileName(step.ImageBaseName, step.Number)}.png";
                        var entry = zip.CreateEntry("word/media/" + fileName, CompressionLevel.NoCompression);
                        using (var s = entry.Open())
                            s.Write(png!, 0, png!.Length);

                        ReportLayout.FitImageCm(pxW, pxH, out double wCm, out double hCm);
                        images[step] = new EmbeddedImage
                        {
                            RelId = $"rIdImg{imageIndex}",
                            FileName = fileName,
                            Cx = (long)Math.Round(wCm * EmuPerCm),
                            Cy = (long)Math.Round(hCm * EmuPerCm),
                        };
                    }

                    WriteXmlEntry(zip, "[Content_Types].xml", WriteContentTypes);
                    WriteXmlEntry(zip, "_rels/.rels", WritePackageRels);
                    WriteXmlEntry(zip, "docProps/core.xml", w => WriteCoreProps(w, model));
                    WriteXmlEntry(zip, "docProps/app.xml", WriteAppProps);
                    WriteXmlEntry(zip, "word/_rels/document.xml.rels", w => WriteDocumentRels(w, images.Values));
                    WriteXmlEntry(zip, "word/styles.xml", WriteStyles);
                    WriteXmlEntry(zip, "word/settings.xml", WriteSettings);
                    WriteXmlEntry(zip, "word/document.xml", w => WriteDocument(w, model, images));
                }

                if (File.Exists(filePath)) File.Delete(filePath);
                File.Move(tempPath, filePath);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { /* ignorieren */ }
                }
            }
        }

        private static void WriteXmlEntry(ZipArchive zip, string name, Action<XmlWriter> write)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var writer = XmlWriter.Create(stream, XmlSettings);
            writer.WriteStartDocument(true);
            write(writer);
            writer.WriteEndDocument();
        }

        private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

        // ───────────────────────────────────────────────────────────────────
        // Paket-Struktur
        // ───────────────────────────────────────────────────────────────────
        private static void WriteContentTypes(XmlWriter w)
        {
            w.WriteStartElement("Types", NsContentTypes);
            Default(w, "rels", "application/vnd.openxmlformats-package.relationships+xml");
            Default(w, "xml", "application/xml");
            Default(w, "png", "image/png");
            Override(w, "/word/document.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml");
            Override(w, "/word/styles.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml");
            Override(w, "/word/settings.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml");
            Override(w, "/docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml");
            Override(w, "/docProps/app.xml", "application/vnd.openxmlformats-officedocument.extended-properties+xml");
            w.WriteEndElement();

            static void Default(XmlWriter x, string ext, string type)
            {
                x.WriteStartElement("Default", NsContentTypes);
                x.WriteAttributeString("Extension", ext);
                x.WriteAttributeString("ContentType", type);
                x.WriteEndElement();
            }

            static void Override(XmlWriter x, string part, string type)
            {
                x.WriteStartElement("Override", NsContentTypes);
                x.WriteAttributeString("PartName", part);
                x.WriteAttributeString("ContentType", type);
                x.WriteEndElement();
            }
        }

        private static void WritePackageRels(XmlWriter w)
        {
            w.WriteStartElement("Relationships", NsPkgRels);
            Relationship(w, "rId1", RelOfficeDocument, "word/document.xml");
            Relationship(w, "rId2", RelCoreProps, "docProps/core.xml");
            Relationship(w, "rId3", RelExtendedProps, "docProps/app.xml");
            w.WriteEndElement();
        }

        private static void WriteDocumentRels(XmlWriter w, IEnumerable<EmbeddedImage> images)
        {
            w.WriteStartElement("Relationships", NsPkgRels);
            Relationship(w, "rIdStyles", RelStyles, "styles.xml");
            Relationship(w, "rIdSettings", RelSettings, "settings.xml");
            Relationship(w, "rIdLink", RelHyperlink, GermanText.ProjectUrl, external: true);
            foreach (var img in images)
                Relationship(w, img.RelId, RelImage, "media/" + img.FileName);
            w.WriteEndElement();
        }

        private static void Relationship(XmlWriter w, string id, string type, string target, bool external = false)
        {
            w.WriteStartElement("Relationship", NsPkgRels);
            w.WriteAttributeString("Id", id);
            w.WriteAttributeString("Type", type);
            w.WriteAttributeString("Target", target);
            if (external) w.WriteAttributeString("TargetMode", "External");
            w.WriteEndElement();
        }

        private static void WriteCoreProps(XmlWriter w, ReportModel model)
        {
            const string NsCp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
            const string NsDc = "http://purl.org/dc/elements/1.1/";
            const string NsDcTerms = "http://purl.org/dc/terms/";
            const string NsXsi = "http://www.w3.org/2001/XMLSchema-instance";
            string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

            w.WriteStartElement("cp", "coreProperties", NsCp);
            w.WriteAttributeString("xmlns", "dc", null, NsDc);
            w.WriteAttributeString("xmlns", "dcterms", null, NsDcTerms);
            w.WriteAttributeString("xmlns", "xsi", null, NsXsi);

            w.WriteElementString("dc", "title", NsDc, ReportLayout.CleanXmlText(model.Title));
            w.WriteElementString("dc", "creator", NsDc, GermanText.ProductName);
            w.WriteElementString("dc", "language", NsDc, "de-DE");

            w.WriteStartElement("dcterms", "created", NsDcTerms);
            w.WriteAttributeString("xsi", "type", NsXsi, "dcterms:W3CDTF");
            w.WriteString(now);
            w.WriteEndElement();

            w.WriteStartElement("dcterms", "modified", NsDcTerms);
            w.WriteAttributeString("xsi", "type", NsXsi, "dcterms:W3CDTF");
            w.WriteString(now);
            w.WriteEndElement();

            w.WriteEndElement();
        }

        private static void WriteAppProps(XmlWriter w)
        {
            const string NsExt = "http://schemas.openxmlformats.org/officeDocument/2006/extended-properties";
            w.WriteStartElement("Properties", NsExt);
            w.WriteElementString("Application", NsExt, GermanText.ProductName);
            w.WriteEndElement();
        }

        private static void WriteSettings(XmlWriter w)
        {
            w.WriteStartElement("w", "settings", NsW);
            // In Word in der Seitenlayout-Ansicht (Hochformat-Seiten) öffnen, nicht als Weblayout
            W(w, "view", "print");
            w.WriteStartElement("w", "zoom", NsW);
            w.WriteAttributeString("w", "percent", NsW, "100");
            w.WriteEndElement();
            W(w, "defaultTabStop", "708");
            w.WriteStartElement("w", "compat", NsW);
            w.WriteStartElement("w", "compatSetting", NsW);
            w.WriteAttributeString("w", "name", NsW, "compatibilityMode");
            w.WriteAttributeString("w", "uri", NsW, "http://schemas.microsoft.com/office/word");
            w.WriteAttributeString("w", "val", NsW, "15");
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement();
        }

        // ───────────────────────────────────────────────────────────────────
        // styles.xml
        // ───────────────────────────────────────────────────────────────────
        private static void WriteStyles(XmlWriter w)
        {
            w.WriteStartElement("w", "styles", NsW);

            // Standard: Segoe UI 10 pt, Sprache Deutsch
            w.WriteStartElement("w", "docDefaults", NsW);
            w.WriteStartElement("w", "rPrDefault", NsW);
            w.WriteStartElement("w", "rPr", NsW);
            w.WriteStartElement("w", "rFonts", NsW);
            w.WriteAttributeString("w", "ascii", NsW, "Segoe UI");
            w.WriteAttributeString("w", "hAnsi", NsW, "Segoe UI");
            w.WriteAttributeString("w", "cs", NsW, "Segoe UI");
            w.WriteAttributeString("w", "eastAsia", NsW, "Segoe UI");
            w.WriteEndElement();
            W(w, "sz", "20");
            W(w, "szCs", "20");
            W(w, "lang", "de-DE");
            w.WriteEndElement(); // rPr
            w.WriteEndElement(); // rPrDefault
            w.WriteStartElement("w", "pPrDefault", NsW);
            w.WriteStartElement("w", "pPr", NsW);
            Spacing(w, before: 0, after: 0, line: 264);
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement(); // docDefaults

            // Absatzformate
            ParagraphStyle(w, "Normal", "Normal", isDefault: true, pPr: null, rPr: null);

            ParagraphStyle(w, "BsrTitel", "BSR Titel",
                pPr: p => Spacing(p, before: 0, after: 80),
                rPr: r => { W(r, "b"); W(r, "color", ColorDark); Size(r, 40); });

            ParagraphStyle(w, "BsrMeta", "BSR Info",
                pPr: p => Spacing(p, before: 0, after: 240),
                rPr: r => { W(r, "color", "777777"); Size(r, 18); });

            ParagraphStyle(w, "BsrAbstand", "BSR Abstand",
                pPr: p => Spacing(p, before: 0, after: 160),
                rPr: null);

            ParagraphStyle(w, "BsrSchritt", "BSR Schritt",
                pPr: p => { W(p, "keepNext"); W(p, "keepLines"); Spacing(p, before: 240, after: 60); },
                rPr: r => { W(r, "b"); W(r, "color", ColorDark); Size(r, 24); });

            ParagraphStyle(w, "BsrZeit", "BSR Zeit",
                pPr: p => { W(p, "keepNext"); Spacing(p, before: 0, after: 80); },
                rPr: r => { W(r, "color", "888888"); Size(r, 18); });

            ParagraphStyle(w, "BsrZelle", "BSR Tabellenwert",
                pPr: p => { W(p, "keepNext"); Spacing(p, before: 0, after: 0); },
                rPr: r => Size(r, 18));

            ParagraphStyle(w, "BsrZelleTitel", "BSR Tabellenbeschriftung",
                pPr: p => { W(p, "keepNext"); Spacing(p, before: 0, after: 0); },
                rPr: r => { W(r, "b"); W(r, "color", "666666"); Size(r, 16); });

            ParagraphStyle(w, "BsrBild", "BSR Bild",
                pPr: p => { Spacing(p, before: 120, after: 120); W(p, "jc", "center"); },
                rPr: null);

            ParagraphStyle(w, "BsrKeinBild", "BSR Kein Screenshot",
                pPr: p => Spacing(p, before: 80, after: 80),
                rPr: r => { W(r, "i"); W(r, "color", "999999"); Size(r, 18); });

            ParagraphStyle(w, "BsrTrenner", "BSR Trennlinie",
                pPr: p =>
                {
                    p.WriteStartElement("w", "pBdr", NsW);
                    p.WriteStartElement("w", "bottom", NsW);
                    p.WriteAttributeString("w", "val", NsW, "single");
                    p.WriteAttributeString("w", "sz", NsW, "4");
                    p.WriteAttributeString("w", "space", NsW, "1");
                    p.WriteAttributeString("w", "color", NsW, ColorBorder);
                    p.WriteEndElement();
                    p.WriteEndElement();
                    Spacing(p, before: 60, after: 240);
                },
                rPr: r => Size(r, 8));

            ParagraphStyle(w, "BsrFusszeile", "BSR Fußzeile",
                pPr: p => { Spacing(p, before: 240, after: 0); W(p, "jc", "center"); },
                rPr: r => { W(r, "color", "888888"); Size(r, 16); });

            // Zeichenformate
            CharacterStyle(w, "BsrMarke", "BSR Schrittnummer", r => { W(r, "b"); W(r, "color", ColorAccent); });
            CharacterStyle(w, "Hyperlink", "Hyperlink", r => { W(r, "color", "0F3460"); W(r, "u", "single"); });

            // Tabellen-Standard (wird von Word erwartet)
            w.WriteStartElement("w", "style", NsW);
            w.WriteAttributeString("w", "type", NsW, "table");
            w.WriteAttributeString("w", "default", NsW, "1");
            w.WriteAttributeString("w", "styleId", NsW, "TableNormal");
            W(w, "name", "Normal Table");
            w.WriteStartElement("w", "tblPr", NsW);
            w.WriteStartElement("w", "tblInd", NsW);
            w.WriteAttributeString("w", "w", NsW, "0");
            w.WriteAttributeString("w", "type", NsW, "dxa");
            w.WriteEndElement();
            w.WriteStartElement("w", "tblCellMar", NsW);
            CellMargin(w, "top", 0);
            CellMargin(w, "left", 108);
            CellMargin(w, "bottom", 0);
            CellMargin(w, "right", 108);
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteEndElement(); // styles
        }

        private static void ParagraphStyle(XmlWriter w, string id, string name, Action<XmlWriter>? pPr, Action<XmlWriter>? rPr, bool isDefault = false)
        {
            w.WriteStartElement("w", "style", NsW);
            w.WriteAttributeString("w", "type", NsW, "paragraph");
            if (isDefault) w.WriteAttributeString("w", "default", NsW, "1");
            w.WriteAttributeString("w", "styleId", NsW, id);
            W(w, "name", name);
            if (!isDefault)
            {
                W(w, "basedOn", "Normal");
                W(w, "qFormat");
            }
            if (pPr != null)
            {
                w.WriteStartElement("w", "pPr", NsW);
                pPr(w);
                w.WriteEndElement();
            }
            if (rPr != null)
            {
                w.WriteStartElement("w", "rPr", NsW);
                rPr(w);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        private static void CharacterStyle(XmlWriter w, string id, string name, Action<XmlWriter> rPr)
        {
            w.WriteStartElement("w", "style", NsW);
            w.WriteAttributeString("w", "type", NsW, "character");
            w.WriteAttributeString("w", "styleId", NsW, id);
            W(w, "name", name);
            w.WriteStartElement("w", "rPr", NsW);
            rPr(w);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        // ───────────────────────────────────────────────────────────────────
        // document.xml
        // ───────────────────────────────────────────────────────────────────
        private static void WriteDocument(XmlWriter w, ReportModel model, Dictionary<ReportStep, EmbeddedImage> images)
        {
            w.WriteStartElement("w", "document", NsW);
            w.WriteAttributeString("xmlns", "w", null, NsW);
            w.WriteAttributeString("xmlns", "r", null, NsR);
            w.WriteAttributeString("xmlns", "wp", null, NsWp);
            w.WriteAttributeString("xmlns", "a", null, NsA);
            w.WriteAttributeString("xmlns", "pic", null, NsPic);

            w.WriteStartElement("w", "body", NsW);

            Paragraph(w, "BsrTitel", model.Title);
            if (!string.IsNullOrEmpty(model.GeneratedText))
                Paragraph(w, "BsrMeta", model.GeneratedText!);

            if (model.Summary != null && model.Summary.Count > 0)
            {
                DetailTable(w, model.Summary);
                Paragraph(w, "BsrAbstand", string.Empty);
            }

            int drawingId = 0;
            foreach (var step in model.Steps)
            {
                // "Schritt 3" (farbig) + ": Beschreibung"
                w.WriteStartElement("w", "p", NsW);
                ParagraphProps(w, "BsrSchritt");
                Run(w, $"{GermanText.Step} {step.Number}", "BsrMarke");
                if (!string.IsNullOrWhiteSpace(step.Text))
                    Run(w, ": " + step.Text, null);
                w.WriteEndElement();

                if (!string.IsNullOrEmpty(step.TimeText))
                {
                    string time = step.TimeText!;
                    if (!string.IsNullOrEmpty(step.DeltaText)) time += $"  (+{step.DeltaText})";
                    Paragraph(w, "BsrZeit", time);
                }

                if (step.Details.Count > 0)
                    DetailTable(w, step.Details);

                if (images.TryGetValue(step, out var img))
                {
                    drawingId++;
                    w.WriteStartElement("w", "p", NsW);
                    ParagraphProps(w, "BsrBild");
                    InlineImage(w, img, drawingId, $"Screenshot zu {GermanText.Step} {step.Number}");
                    w.WriteEndElement();
                }
                else
                {
                    Paragraph(w, "BsrKeinBild", GermanText.NoScreenshot);
                }

                Paragraph(w, "BsrTrenner", string.Empty);
            }

            // Fußzeile mit Link
            w.WriteStartElement("w", "p", NsW);
            ParagraphProps(w, "BsrFusszeile");
            Run(w, GermanText.GeneratedWith + " ", null);
            w.WriteStartElement("w", "hyperlink", NsW);
            w.WriteAttributeString("r", "id", NsR, "rIdLink");
            w.WriteAttributeString("w", "history", NsW, "1");
            Run(w, GermanText.ProductName, "Hyperlink");
            w.WriteEndElement();
            w.WriteEndElement();

            // Seite: A4 Hochformat, 2 cm Rand. Die Ausrichtung wird ausdrücklich gesetzt,
            // damit Word, LibreOffice und Google Docs das Dokument immer hochkant öffnen.
            w.WriteStartElement("w", "sectPr", NsW);
            w.WriteStartElement("w", "pgSz", NsW);
            w.WriteAttributeString("w", "w", NsW, Num(PageWidthTwips));
            w.WriteAttributeString("w", "h", NsW, Num(PageHeightTwips));
            w.WriteAttributeString("w", "orient", NsW, "portrait");
            w.WriteEndElement();
            int margin = (int)Math.Round(ReportLayout.MarginCm * TwipsPerCm);
            w.WriteStartElement("w", "pgMar", NsW);
            w.WriteAttributeString("w", "top", NsW, Num(margin));
            w.WriteAttributeString("w", "right", NsW, Num(margin));
            w.WriteAttributeString("w", "bottom", NsW, Num(margin));
            w.WriteAttributeString("w", "left", NsW, Num(margin));
            w.WriteAttributeString("w", "header", NsW, "708");
            w.WriteAttributeString("w", "footer", NsW, "708");
            w.WriteAttributeString("w", "gutter", NsW, "0");
            w.WriteEndElement();
            w.WriteEndElement(); // sectPr

            w.WriteEndElement(); // body
            w.WriteEndElement(); // document
        }

        private static void Paragraph(XmlWriter w, string style, string text)
        {
            w.WriteStartElement("w", "p", NsW);
            ParagraphProps(w, style);
            if (!string.IsNullOrEmpty(text)) Run(w, text, null);
            w.WriteEndElement();
        }

        private static void ParagraphProps(XmlWriter w, string style)
        {
            w.WriteStartElement("w", "pPr", NsW);
            W(w, "pStyle", style);
            w.WriteEndElement();
        }

        /// <summary>Textlauf; Zeilenumbrüche werden zu &lt;w:br/&gt;.</summary>
        private static void Run(XmlWriter w, string text, string? charStyle)
        {
            w.WriteStartElement("w", "r", NsW);
            if (charStyle != null)
            {
                w.WriteStartElement("w", "rPr", NsW);
                W(w, "rStyle", charStyle);
                w.WriteEndElement();
            }

            string[] lines = ReportLayout.SplitLines(text);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) W(w, "br");
                w.WriteStartElement("w", "t", NsW);
                w.WriteAttributeString("xml", "space", null, "preserve");
                w.WriteString(ReportLayout.CleanXmlText(lines[i]));
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        private static void DetailTable(XmlWriter w, List<ReportDetail> rows)
        {
            int total = (int)Math.Round(ReportLayout.TextWidthCm * TwipsPerCm);
            int col1 = (int)Math.Round(ReportLayout.LabelColumnCm * TwipsPerCm);
            int col2 = total - col1;

            w.WriteStartElement("w", "tbl", NsW);

            w.WriteStartElement("w", "tblPr", NsW);
            W(w, "tblStyle", "TableNormal");
            w.WriteStartElement("w", "tblW", NsW);
            w.WriteAttributeString("w", "w", NsW, Num(total));
            w.WriteAttributeString("w", "type", NsW, "dxa");
            w.WriteEndElement();
            w.WriteStartElement("w", "tblBorders", NsW);
            foreach (var side in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
            {
                w.WriteStartElement("w", side, NsW);
                w.WriteAttributeString("w", "val", NsW, "single");
                w.WriteAttributeString("w", "sz", NsW, "4");
                w.WriteAttributeString("w", "space", NsW, "0");
                w.WriteAttributeString("w", "color", NsW, ColorBorder);
                w.WriteEndElement();
            }
            w.WriteEndElement();
            W(w, "tblLayout", null, ("type", "fixed"));
            w.WriteStartElement("w", "tblCellMar", NsW);
            CellMargin(w, "top", 45);
            CellMargin(w, "left", 85);
            CellMargin(w, "bottom", 45);
            CellMargin(w, "right", 85);
            w.WriteEndElement();
            w.WriteStartElement("w", "tblLook", NsW);
            w.WriteAttributeString("w", "val", NsW, "0000");
            w.WriteAttributeString("w", "firstRow", NsW, "0");
            w.WriteAttributeString("w", "lastRow", NsW, "0");
            w.WriteAttributeString("w", "firstColumn", NsW, "0");
            w.WriteAttributeString("w", "lastColumn", NsW, "0");
            w.WriteAttributeString("w", "noHBand", NsW, "1");
            w.WriteAttributeString("w", "noVBand", NsW, "1");
            w.WriteEndElement();
            w.WriteEndElement(); // tblPr

            w.WriteStartElement("w", "tblGrid", NsW);
            W(w, "gridCol", null, ("w", Num(col1)));
            W(w, "gridCol", null, ("w", Num(col2)));
            w.WriteEndElement();

            foreach (var row in rows)
            {
                w.WriteStartElement("w", "tr", NsW);
                w.WriteStartElement("w", "trPr", NsW);
                W(w, "cantSplit");
                w.WriteEndElement();

                Cell(w, col1, ColorLabelBg, "BsrZelleTitel", row.Label);
                Cell(w, col2, null, "BsrZelle", row.Value);

                w.WriteEndElement(); // tr
            }

            w.WriteEndElement(); // tbl
        }

        private static void Cell(XmlWriter w, int width, string? fill, string style, string text)
        {
            w.WriteStartElement("w", "tc", NsW);
            w.WriteStartElement("w", "tcPr", NsW);
            w.WriteStartElement("w", "tcW", NsW);
            w.WriteAttributeString("w", "w", NsW, Num(width));
            w.WriteAttributeString("w", "type", NsW, "dxa");
            w.WriteEndElement();
            if (fill != null)
            {
                w.WriteStartElement("w", "shd", NsW);
                w.WriteAttributeString("w", "val", NsW, "clear");
                w.WriteAttributeString("w", "color", NsW, "auto");
                w.WriteAttributeString("w", "fill", NsW, fill);
                w.WriteEndElement();
            }
            w.WriteEndElement(); // tcPr
            Paragraph(w, style, text);
            w.WriteEndElement(); // tc
        }

        private static void CellMargin(XmlWriter w, string side, int twips)
        {
            w.WriteStartElement("w", side, NsW);
            w.WriteAttributeString("w", "w", NsW, Num(twips));
            w.WriteAttributeString("w", "type", NsW, "dxa");
            w.WriteEndElement();
        }

        private static void InlineImage(XmlWriter w, EmbeddedImage img, int id, string description)
        {
            w.WriteStartElement("w", "r", NsW);
            w.WriteStartElement("w", "drawing", NsW);

            w.WriteStartElement("wp", "inline", NsWp);
            w.WriteAttributeString("distT", "0");
            w.WriteAttributeString("distB", "0");
            w.WriteAttributeString("distL", "0");
            w.WriteAttributeString("distR", "0");

            w.WriteStartElement("wp", "extent", NsWp);
            w.WriteAttributeString("cx", Num(img.Cx));
            w.WriteAttributeString("cy", Num(img.Cy));
            w.WriteEndElement();

            w.WriteStartElement("wp", "effectExtent", NsWp);
            w.WriteAttributeString("l", "0");
            w.WriteAttributeString("t", "0");
            w.WriteAttributeString("r", "0");
            w.WriteAttributeString("b", "0");
            w.WriteEndElement();

            w.WriteStartElement("wp", "docPr", NsWp);
            w.WriteAttributeString("id", Num(id));
            w.WriteAttributeString("name", $"Screenshot {id}");
            w.WriteAttributeString("descr", description);
            w.WriteEndElement();

            w.WriteStartElement("wp", "cNvGraphicFramePr", NsWp);
            w.WriteStartElement("a", "graphicFrameLocks", NsA);
            w.WriteAttributeString("noChangeAspect", "1");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("a", "graphic", NsA);
            w.WriteStartElement("a", "graphicData", NsA);
            w.WriteAttributeString("uri", NsPic);

            w.WriteStartElement("pic", "pic", NsPic);

            w.WriteStartElement("pic", "nvPicPr", NsPic);
            w.WriteStartElement("pic", "cNvPr", NsPic);
            w.WriteAttributeString("id", Num(id));
            w.WriteAttributeString("name", img.FileName);
            w.WriteEndElement();
            w.WriteStartElement("pic", "cNvPicPr", NsPic);
            w.WriteEndElement();
            w.WriteEndElement(); // nvPicPr

            w.WriteStartElement("pic", "blipFill", NsPic);
            w.WriteStartElement("a", "blip", NsA);
            w.WriteAttributeString("r", "embed", NsR, img.RelId);
            w.WriteEndElement();
            w.WriteStartElement("a", "stretch", NsA);
            w.WriteStartElement("a", "fillRect", NsA);
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement(); // blipFill

            w.WriteStartElement("pic", "spPr", NsPic);
            w.WriteStartElement("a", "xfrm", NsA);
            w.WriteStartElement("a", "off", NsA);
            w.WriteAttributeString("x", "0");
            w.WriteAttributeString("y", "0");
            w.WriteEndElement();
            w.WriteStartElement("a", "ext", NsA);
            w.WriteAttributeString("cx", Num(img.Cx));
            w.WriteAttributeString("cy", Num(img.Cy));
            w.WriteEndElement();
            w.WriteEndElement(); // xfrm
            w.WriteStartElement("a", "prstGeom", NsA);
            w.WriteAttributeString("prst", "rect");
            w.WriteStartElement("a", "avLst", NsA);
            w.WriteEndElement();
            w.WriteEndElement();
            // dünner grauer Rahmen um den Screenshot
            w.WriteStartElement("a", "ln", NsA);
            w.WriteAttributeString("w", "6350");
            w.WriteStartElement("a", "solidFill", NsA);
            w.WriteStartElement("a", "srgbClr", NsA);
            w.WriteAttributeString("val", "D0D0D0");
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement(); // ln
            w.WriteEndElement(); // spPr

            w.WriteEndElement(); // pic:pic
            w.WriteEndElement(); // graphicData
            w.WriteEndElement(); // graphic
            w.WriteEndElement(); // wp:inline

            w.WriteEndElement(); // w:drawing
            w.WriteEndElement(); // w:r
        }

        // ───────────────────────────────────────────────────────────────────
        // Kleine Helfer
        // ───────────────────────────────────────────────────────────────────

        /// <summary>Schreibt &lt;w:name w:val="..."/&gt; (val optional) plus weitere w:-Attribute.</summary>
        private static void W(XmlWriter w, string name, string? val = null, params (string Name, string Value)[] attributes)
        {
            w.WriteStartElement("w", name, NsW);
            if (val != null) w.WriteAttributeString("w", "val", NsW, val);
            foreach (var (attrName, attrValue) in attributes)
                w.WriteAttributeString("w", attrName, NsW, attrValue);
            w.WriteEndElement();
        }

        private static void Spacing(XmlWriter w, int before, int after, int? line = null)
        {
            w.WriteStartElement("w", "spacing", NsW);
            w.WriteAttributeString("w", "before", NsW, Num(before));
            w.WriteAttributeString("w", "after", NsW, Num(after));
            if (line.HasValue)
            {
                w.WriteAttributeString("w", "line", NsW, Num(line.Value));
                w.WriteAttributeString("w", "lineRule", NsW, "auto");
            }
            w.WriteEndElement();
        }

        private static void Size(XmlWriter w, int halfPoints)
        {
            W(w, "sz", Num(halfPoints));
            W(w, "szCs", Num(halfPoints));
        }
    }
}
