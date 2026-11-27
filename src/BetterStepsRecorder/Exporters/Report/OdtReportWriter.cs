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
    /// Schreibt ein <see cref="ReportModel"/> als OpenDocument-Textdatei (.odt) inkl. eingebetteter Screenshots.
    /// Öffnet sich in LibreOffice/OpenOffice und in Microsoft Word.
    /// </summary>
    public static class OdtReportWriter
    {
        private const string NsOffice = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
        private const string NsStyle = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
        private const string NsText = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
        private const string NsTable = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
        private const string NsDraw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
        private const string NsFo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
        private const string NsSvg = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
        private const string NsXlink = "http://www.w3.org/1999/xlink";
        private const string NsDc = "http://purl.org/dc/elements/1.1/";
        private const string NsMeta = "urn:oasis:names:tc:opendocument:xmlns:meta:1.0";
        private const string NsManifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
        private const string OdfVersion = "1.2";

        private const double PageWidthCm = ReportLayout.PageWidthCm;
        private const double PageHeightCm = ReportLayout.PageHeightCm;
        private const double MarginCm = ReportLayout.MarginCm;
        private const double MaxImageWidthCm = ReportLayout.TextWidthCm;

        private static readonly XmlWriterSettings XmlSettings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false), // ODF erwartet UTF-8 ohne BOM
            Indent = false,
            CloseOutput = false,
        };

        private sealed class EmbeddedImage
        {
            public string Path = string.Empty;
            public double WidthCm;
            public double HeightCm;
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
                    // 1) "mimetype" MUSS der erste Eintrag sein und unkomprimiert gespeichert werden.
                    var mimeEntry = zip.CreateEntry("mimetype", CompressionLevel.NoCompression);
                    using (var s = mimeEntry.Open())
                    {
                        byte[] mime = Encoding.ASCII.GetBytes("application/vnd.oasis.opendocument.text");
                        s.Write(mime, 0, mime.Length);
                    }

                    // 2) Bilder einbetten (einzeln laden, um den Speicher zu schonen)
                    var images = new Dictionary<ReportStep, EmbeddedImage>();
                    foreach (var step in model.Steps)
                    {
                        if (step.LoadImage == null) continue;
                        byte[]? png;
                        try { png = step.LoadImage(); }
                        catch { png = null; }

                        if (!PngInfo.TryGetSize(png, out int pxW, out int pxH)) continue;

                        string entryPath = $"Pictures/{ReportLayout.SafeFileName(step.ImageBaseName, step.Number)}.png";
                        var entry = zip.CreateEntry(entryPath, CompressionLevel.NoCompression); // PNG ist bereits komprimiert
                        using (var s = entry.Open())
                            s.Write(png!, 0, png!.Length);

                        // Pixel → cm (96 dpi), dann proportional auf die Seite einpassen
                        ReportLayout.FitImageCm(pxW, pxH, out double wCm, out double hCm);
                        images[step] = new EmbeddedImage { Path = entryPath, WidthCm = wCm, HeightCm = hCm };
                    }

                    WriteXmlEntry(zip, "content.xml", w => WriteContent(w, model, images));
                    WriteXmlEntry(zip, "styles.xml", WriteStyles);
                    WriteXmlEntry(zip, "meta.xml", w => WriteMeta(w, model));
                    WriteXmlEntry(zip, "META-INF/manifest.xml", w => WriteManifest(w, images.Values));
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
            writer.WriteStartDocument();
            write(writer);
            writer.WriteEndDocument();
        }


        /// <summary>Längenangabe immer mit Punkt als Dezimaltrenner (deutsche Windows-Einstellung würde sonst "5,2cm" schreiben).</summary>
        private static string Cm(double value) => value.ToString("0.###", CultureInfo.InvariantCulture) + "cm";

        // ───────────────────────────────────────────────────────────────────
        // content.xml
        // ───────────────────────────────────────────────────────────────────
        private static void WriteContent(XmlWriter w, ReportModel model, Dictionary<ReportStep, EmbeddedImage> images)
        {
            w.WriteStartElement("office", "document-content", NsOffice);
            DeclareNamespaces(w);
            w.WriteAttributeString("version", NsOffice, OdfVersion);

            w.WriteStartElement("automatic-styles", NsOffice);
            WriteAutomaticStyles(w);
            w.WriteEndElement();

            w.WriteStartElement("body", NsOffice);
            w.WriteStartElement("text", NsOffice);

            // Titel
            Paragraph(w, "P_Title", model.Title);

            if (!string.IsNullOrEmpty(model.GeneratedText))
                Paragraph(w, "P_Meta", model.GeneratedText!);

            if (model.Summary != null && model.Summary.Count > 0)
            {
                WriteDetailTable(w, "Zusammenfassung", model.Summary);
                Paragraph(w, "P_Spacer", string.Empty);
            }

            int tableIndex = 0;
            foreach (var step in model.Steps)
            {
                // Überschrift: "Schritt 3" (farbig) + Beschreibung
                w.WriteStartElement("p", NsText);
                w.WriteAttributeString("style-name", NsText, "P_StepHeader");
                w.WriteStartElement("span", NsText);
                w.WriteAttributeString("style-name", NsText, "T_Badge");
                w.WriteString($"{GermanText.Step} {step.Number}");
                w.WriteEndElement();
                if (!string.IsNullOrWhiteSpace(step.Text))
                {
                    w.WriteString(": ");
                    WriteMultilineText(w, step.Text);
                }
                w.WriteEndElement();

                if (!string.IsNullOrEmpty(step.TimeText))
                {
                    string time = step.TimeText!;
                    if (!string.IsNullOrEmpty(step.DeltaText)) time += $"  (+{step.DeltaText})";
                    Paragraph(w, "P_Time", time);
                }

                if (step.Details.Count > 0)
                {
                    tableIndex++;
                    WriteDetailTable(w, $"Details{tableIndex}", step.Details);
                }

                if (images.TryGetValue(step, out var img))
                {
                    w.WriteStartElement("p", NsText);
                    w.WriteAttributeString("style-name", NsText, "P_Image");

                    w.WriteStartElement("frame", NsDraw);
                    w.WriteAttributeString("style-name", NsDraw, "fr_Image");
                    w.WriteAttributeString("name", NsDraw, $"Screenshot {step.Number}");
                    w.WriteAttributeString("anchor-type", NsText, "as-char");
                    w.WriteAttributeString("width", NsSvg, Cm(img.WidthCm));
                    w.WriteAttributeString("height", NsSvg, Cm(img.HeightCm));
                    w.WriteAttributeString("z-index", NsDraw, "0");

                    w.WriteStartElement("image", NsDraw);
                    w.WriteAttributeString("href", NsXlink, img.Path);
                    w.WriteAttributeString("type", NsXlink, "simple");
                    w.WriteAttributeString("show", NsXlink, "embed");
                    w.WriteAttributeString("actuate", NsXlink, "onLoad");
                    w.WriteEndElement(); // draw:image

                    w.WriteStartElement("desc", NsSvg);
                    w.WriteString($"Screenshot zu {GermanText.Step} {step.Number}");
                    w.WriteEndElement(); // svg:desc

                    w.WriteEndElement(); // draw:frame
                    w.WriteEndElement(); // text:p
                }
                else
                {
                    Paragraph(w, "P_NoShot", GermanText.NoScreenshot);
                }

                Paragraph(w, "P_Separator", string.Empty);
            }

            // Fußzeile mit Link
            w.WriteStartElement("p", NsText);
            w.WriteAttributeString("style-name", NsText, "P_Footer");
            w.WriteString($"{GermanText.GeneratedWith} ");
            w.WriteStartElement("a", NsText);
            w.WriteAttributeString("type", NsXlink, "simple");
            w.WriteAttributeString("href", NsXlink, GermanText.ProjectUrl);
            w.WriteAttributeString("style-name", NsText, "Internet_20_link");
            w.WriteString(GermanText.ProductName);
            w.WriteEndElement(); // text:a
            w.WriteEndElement(); // text:p

            w.WriteEndElement(); // office:text
            w.WriteEndElement(); // office:body
            w.WriteEndElement(); // office:document-content
        }

        private static void WriteDetailTable(XmlWriter w, string name, List<ReportDetail> rows)
        {
            w.WriteStartElement("table", NsTable);
            w.WriteAttributeString("name", NsTable, name);
            w.WriteAttributeString("style-name", NsTable, "Tbl");

            w.WriteStartElement("table-column", NsTable);
            w.WriteAttributeString("style-name", NsTable, "Tbl.A");
            w.WriteEndElement();
            w.WriteStartElement("table-column", NsTable);
            w.WriteAttributeString("style-name", NsTable, "Tbl.B");
            w.WriteEndElement();

            foreach (var row in rows)
            {
                w.WriteStartElement("table-row", NsTable);

                w.WriteStartElement("table-cell", NsTable);
                w.WriteAttributeString("style-name", NsTable, "Tbl.Label");
                w.WriteAttributeString("value-type", NsOffice, "string");
                Paragraph(w, "P_CellLabel", row.Label);
                w.WriteEndElement();

                w.WriteStartElement("table-cell", NsTable);
                w.WriteAttributeString("style-name", NsTable, "Tbl.Value");
                w.WriteAttributeString("value-type", NsOffice, "string");
                Paragraph(w, "P_Cell", row.Value);
                w.WriteEndElement();

                w.WriteEndElement(); // table-row
            }

            w.WriteEndElement(); // table
        }

        private static void Paragraph(XmlWriter w, string style, string text)
        {
            w.WriteStartElement("p", NsText);
            w.WriteAttributeString("style-name", NsText, style);
            WriteMultilineText(w, text);
            w.WriteEndElement();
        }

        /// <summary>Schreibt Text; Zeilenumbrüche werden zu &lt;text:line-break/&gt;, Steuerzeichen werden entfernt.</summary>
        private static void WriteMultilineText(XmlWriter w, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] lines = ReportLayout.SplitLines(text);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    w.WriteStartElement("line-break", NsText);
                    w.WriteEndElement();
                }
                w.WriteString(ReportLayout.CleanXmlText(lines[i]));
            }
        }


        private static void WriteAutomaticStyles(XmlWriter w)
        {
            ParagraphStyle(w, "P_Title", p =>
            {
                p.WriteAttributeString("margin-bottom", NsFo, "0.15cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "20pt");
                t.WriteAttributeString("font-weight", NsFo, "bold");
                t.WriteAttributeString("color", NsFo, "#1a1a2e");
            });

            ParagraphStyle(w, "P_Meta", p =>
            {
                p.WriteAttributeString("margin-bottom", NsFo, "0.35cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "9pt");
                t.WriteAttributeString("color", NsFo, "#777777");
            });

            ParagraphStyle(w, "P_Spacer", p =>
            {
                p.WriteAttributeString("margin-bottom", NsFo, "0.2cm");
            }, null);

            ParagraphStyle(w, "P_StepHeader", p =>
            {
                p.WriteAttributeString("margin-top", NsFo, "0.4cm");
                p.WriteAttributeString("margin-bottom", NsFo, "0.1cm");
                p.WriteAttributeString("keep-with-next", NsFo, "always");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "12pt");
                t.WriteAttributeString("font-weight", NsFo, "bold");
                t.WriteAttributeString("color", NsFo, "#1a1a2e");
            });

            // Zeichenformat für "Schritt N"
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, "T_Badge");
            w.WriteAttributeString("family", NsStyle, "text");
            w.WriteStartElement("text-properties", NsStyle);
            w.WriteAttributeString("color", NsFo, "#e94560");
            w.WriteAttributeString("font-weight", NsFo, "bold");
            w.WriteEndElement();
            w.WriteEndElement();

            ParagraphStyle(w, "P_Time", p =>
            {
                p.WriteAttributeString("margin-bottom", NsFo, "0.15cm");
                p.WriteAttributeString("keep-with-next", NsFo, "always");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "9pt");
                t.WriteAttributeString("color", NsFo, "#888888");
            });

            ParagraphStyle(w, "P_Cell", p =>
            {
                p.WriteAttributeString("margin-top", NsFo, "0cm");
                p.WriteAttributeString("margin-bottom", NsFo, "0cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "9pt");
            });

            ParagraphStyle(w, "P_CellLabel", p =>
            {
                p.WriteAttributeString("margin-top", NsFo, "0cm");
                p.WriteAttributeString("margin-bottom", NsFo, "0cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "8pt");
                t.WriteAttributeString("color", NsFo, "#666666");
                t.WriteAttributeString("font-weight", NsFo, "bold");
            });

            ParagraphStyle(w, "P_Image", p =>
            {
                p.WriteAttributeString("text-align", NsFo, "center");
                p.WriteAttributeString("margin-top", NsFo, "0.2cm");
                p.WriteAttributeString("margin-bottom", NsFo, "0.2cm");
            }, null);

            ParagraphStyle(w, "P_NoShot", p =>
            {
                p.WriteAttributeString("margin-top", NsFo, "0.15cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "9pt");
                t.WriteAttributeString("font-style", NsFo, "italic");
                t.WriteAttributeString("color", NsFo, "#999999");
            });

            ParagraphStyle(w, "P_Separator", p =>
            {
                p.WriteAttributeString("margin-top", NsFo, "0.1cm");
                p.WriteAttributeString("margin-bottom", NsFo, "0.3cm");
                p.WriteAttributeString("border-bottom", NsFo, "0.5pt solid #d9d9d9");
                p.WriteAttributeString("padding-bottom", NsFo, "0.05cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "4pt");
            });

            ParagraphStyle(w, "P_Footer", p =>
            {
                p.WriteAttributeString("text-align", NsFo, "center");
                p.WriteAttributeString("margin-top", NsFo, "0.4cm");
            }, t =>
            {
                t.WriteAttributeString("font-size", NsFo, "8pt");
                t.WriteAttributeString("color", NsFo, "#888888");
            });

            // Tabelle (Zusammenfassung / Details)
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, "Tbl");
            w.WriteAttributeString("family", NsStyle, "table");
            w.WriteStartElement("table-properties", NsStyle);
            w.WriteAttributeString("width", NsStyle, Cm(MaxImageWidthCm));
            w.WriteAttributeString("align", NsTable, "left");
            w.WriteAttributeString("margin-top", NsFo, "0.1cm");
            w.WriteAttributeString("margin-bottom", NsFo, "0.1cm");
            w.WriteAttributeString("keep-with-next", NsFo, "always");
            w.WriteEndElement();
            w.WriteEndElement();

            TableColumnStyle(w, "Tbl.A", ReportLayout.LabelColumnCm);
            TableColumnStyle(w, "Tbl.B", MaxImageWidthCm - ReportLayout.LabelColumnCm);
            TableCellStyle(w, "Tbl.Label", "#f0f2f5");
            TableCellStyle(w, "Tbl.Value", null);

            // Rahmen für Screenshots (als Zeichen verankert → bleibt im Textfluss, funktioniert auch in Word)
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, "fr_Image");
            w.WriteAttributeString("family", NsStyle, "graphic");
            w.WriteStartElement("graphic-properties", NsStyle);
            w.WriteAttributeString("vertical-pos", NsStyle, "top");
            w.WriteAttributeString("vertical-rel", NsStyle, "baseline");
            w.WriteAttributeString("horizontal-pos", NsStyle, "center");
            w.WriteAttributeString("horizontal-rel", NsStyle, "paragraph");
            w.WriteAttributeString("border", NsFo, "0.5pt solid #d0d0d0");
            w.WriteAttributeString("padding", NsFo, "0cm");
            w.WriteAttributeString("fill", NsDraw, "none");
            w.WriteAttributeString("stroke", NsDraw, "none");
            w.WriteAttributeString("mirror", NsStyle, "none");
            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void ParagraphStyle(XmlWriter w, string name, Action<XmlWriter>? paragraphProps, Action<XmlWriter>? textProps)
        {
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, name);
            w.WriteAttributeString("family", NsStyle, "paragraph");
            w.WriteAttributeString("parent-style-name", NsStyle, "Standard");
            if (paragraphProps != null)
            {
                w.WriteStartElement("paragraph-properties", NsStyle);
                paragraphProps(w);
                w.WriteEndElement();
            }
            if (textProps != null)
            {
                w.WriteStartElement("text-properties", NsStyle);
                textProps(w);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        private static void TableColumnStyle(XmlWriter w, string name, double widthCm)
        {
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, name);
            w.WriteAttributeString("family", NsStyle, "table-column");
            w.WriteStartElement("table-column-properties", NsStyle);
            w.WriteAttributeString("column-width", NsStyle, Cm(widthCm));
            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void TableCellStyle(XmlWriter w, string name, string? background)
        {
            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, name);
            w.WriteAttributeString("family", NsStyle, "table-cell");
            w.WriteStartElement("table-cell-properties", NsStyle);
            w.WriteAttributeString("padding", NsFo, "0.08cm");
            w.WriteAttributeString("border", NsFo, "0.5pt solid #d9d9d9");
            if (background != null) w.WriteAttributeString("background-color", NsFo, background);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        // ───────────────────────────────────────────────────────────────────
        // styles.xml
        // ───────────────────────────────────────────────────────────────────
        private static void WriteStyles(XmlWriter w)
        {
            w.WriteStartElement("office", "document-styles", NsOffice);
            DeclareNamespaces(w);
            w.WriteAttributeString("version", NsOffice, OdfVersion);

            w.WriteStartElement("font-face-decls", NsOffice);
            w.WriteStartElement("font-face", NsStyle);
            w.WriteAttributeString("name", NsStyle, "Segoe UI");
            w.WriteAttributeString("font-family", NsSvg, "'Segoe UI'");
            w.WriteAttributeString("font-family-generic", NsStyle, "swiss");
            w.WriteAttributeString("font-pitch", NsStyle, "variable");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("styles", NsOffice);

            // Standardformat für Absätze: Schrift, Sprache Deutsch
            w.WriteStartElement("default-style", NsStyle);
            w.WriteAttributeString("family", NsStyle, "paragraph");
            w.WriteStartElement("paragraph-properties", NsStyle);
            w.WriteAttributeString("line-height", NsFo, "115%");
            w.WriteEndElement();
            w.WriteStartElement("text-properties", NsStyle);
            w.WriteAttributeString("font-name", NsStyle, "Segoe UI");
            w.WriteAttributeString("font-size", NsFo, "10pt");
            w.WriteAttributeString("language", NsFo, "de");
            w.WriteAttributeString("country", NsFo, "DE");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, "Standard");
            w.WriteAttributeString("family", NsStyle, "paragraph");
            w.WriteAttributeString("class", NsStyle, "text");
            w.WriteEndElement();

            w.WriteStartElement("style", NsStyle);
            w.WriteAttributeString("name", NsStyle, "Internet_20_link");
            w.WriteAttributeString("display-name", NsStyle, "Internet Link");
            w.WriteAttributeString("family", NsStyle, "text");
            w.WriteStartElement("text-properties", NsStyle);
            w.WriteAttributeString("color", NsFo, "#0f3460");
            w.WriteAttributeString("text-underline-style", NsStyle, "solid");
            w.WriteAttributeString("text-underline-width", NsStyle, "auto");
            w.WriteAttributeString("text-underline-color", NsStyle, "font-color");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteEndElement(); // office:styles

            w.WriteStartElement("automatic-styles", NsOffice);
            w.WriteStartElement("page-layout", NsStyle);
            w.WriteAttributeString("name", NsStyle, "pm1");
            w.WriteStartElement("page-layout-properties", NsStyle);
            w.WriteAttributeString("page-width", NsFo, Cm(PageWidthCm));
            w.WriteAttributeString("page-height", NsFo, Cm(PageHeightCm));
            w.WriteAttributeString("print-orientation", NsStyle, "portrait");
            w.WriteAttributeString("margin-top", NsFo, Cm(MarginCm));
            w.WriteAttributeString("margin-bottom", NsFo, Cm(MarginCm));
            w.WriteAttributeString("margin-left", NsFo, Cm(MarginCm));
            w.WriteAttributeString("margin-right", NsFo, Cm(MarginCm));
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndElement(); // office:automatic-styles

            w.WriteStartElement("master-styles", NsOffice);
            w.WriteStartElement("master-page", NsStyle);
            w.WriteAttributeString("name", NsStyle, "Standard");
            w.WriteAttributeString("page-layout-name", NsStyle, "pm1");
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteEndElement(); // office:document-styles
        }

        // ───────────────────────────────────────────────────────────────────
        // meta.xml / manifest.xml
        // ───────────────────────────────────────────────────────────────────
        private static void WriteMeta(XmlWriter w, ReportModel model)
        {
            w.WriteStartElement("office", "document-meta", NsOffice);
            w.WriteAttributeString("xmlns", "office", null, NsOffice);
            w.WriteAttributeString("xmlns", "dc", null, NsDc);
            w.WriteAttributeString("xmlns", "meta", null, NsMeta);
            w.WriteAttributeString("version", NsOffice, OdfVersion);

            w.WriteStartElement("meta", NsOffice);
            w.WriteElementString("generator", NsMeta, GermanText.ProductName);
            w.WriteElementString("title", NsDc, ReportLayout.CleanXmlText(model.Title));
            w.WriteElementString("language", NsDc, "de-DE");
            w.WriteElementString("date", NsDc, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            w.WriteElementString("creation-date", NsMeta, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            w.WriteEndElement();

            w.WriteEndElement();
        }

        private static void WriteManifest(XmlWriter w, IEnumerable<EmbeddedImage> images)
        {
            w.WriteStartElement("manifest", "manifest", NsManifest);
            w.WriteAttributeString("version", NsManifest, OdfVersion);

            ManifestEntry(w, "/", "application/vnd.oasis.opendocument.text", withVersion: true);
            ManifestEntry(w, "content.xml", "text/xml");
            ManifestEntry(w, "styles.xml", "text/xml");
            ManifestEntry(w, "meta.xml", "text/xml");
            foreach (var img in images)
                ManifestEntry(w, img.Path, "image/png");

            w.WriteEndElement();
        }

        private static void ManifestEntry(XmlWriter w, string path, string mediaType, bool withVersion = false)
        {
            w.WriteStartElement("file-entry", NsManifest);
            w.WriteAttributeString("full-path", NsManifest, path);
            if (withVersion) w.WriteAttributeString("version", NsManifest, OdfVersion);
            w.WriteAttributeString("media-type", NsManifest, mediaType);
            w.WriteEndElement();
        }

        private static void DeclareNamespaces(XmlWriter w)
        {
            w.WriteAttributeString("xmlns", "office", null, NsOffice);
            w.WriteAttributeString("xmlns", "style", null, NsStyle);
            w.WriteAttributeString("xmlns", "text", null, NsText);
            w.WriteAttributeString("xmlns", "table", null, NsTable);
            w.WriteAttributeString("xmlns", "draw", null, NsDraw);
            w.WriteAttributeString("xmlns", "fo", null, NsFo);
            w.WriteAttributeString("xmlns", "svg", null, NsSvg);
            w.WriteAttributeString("xmlns", "xlink", null, NsXlink);
        }
    }
}
