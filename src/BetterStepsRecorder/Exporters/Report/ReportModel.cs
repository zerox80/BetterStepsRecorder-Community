using System;
using System.Collections.Generic;

namespace BetterStepsRecorder.Exporters.Report
{
    /// <summary>
    /// Formatunabhängige Beschreibung eines Exports (Titel, Zusammenfassung, Schritte).
    /// Wird von HTML-, PDF- und ODT-Export gemeinsam genutzt.
    /// </summary>
    public sealed class ReportModel
    {
        public string Title { get; set; } = GermanText.DefaultDocumentName;

        /// <summary>z. B. "Erstellt am 27.11.2026, 14:05" – null, wenn ausgeblendet.</summary>
        public string? GeneratedText { get; set; }

        /// <summary>Zusammenfassung (Schritte, Beginn, Ende, Dauer) – null, wenn ausgeblendet.</summary>
        public List<ReportDetail>? Summary { get; set; }

        public List<ReportStep> Steps { get; } = new List<ReportStep>();
    }

    public sealed class ReportDetail
    {
        public ReportDetail(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class ReportStep
    {
        public int Number { get; set; }
        public string Text { get; set; } = string.Empty;

        /// <summary>Zeitangabe, z. B. "14:05:01 → 14:05:07" – null, wenn ausgeblendet.</summary>
        public string? TimeText { get; set; }

        /// <summary>Abstand zum vorherigen Schritt, z. B. "6 s" – null beim ersten Schritt.</summary>
        public string? DeltaText { get; set; }

        public List<ReportDetail> Details { get; } = new List<ReportDetail>();

        /// <summary>Dateiname (ohne Endung) für den Screenshot, z. B. "step_3_ab12cd34".</summary>
        public string ImageBaseName { get; set; } = string.Empty;

        /// <summary>Lädt den Screenshot als PNG-Bytes (oder null). Null, wenn kein Screenshot existiert.</summary>
        public Func<byte[]?>? LoadImage { get; set; }

        public bool HasImage => LoadImage != null;
    }

    /// <summary>Gemeinsame Layout-Hilfen für die Dokument-Exporte (ODT, DOCX).</summary>
    public static class ReportLayout
    {
        // A4 hoch, 2 cm Rand → 17 cm nutzbare Breite
        public const double PageWidthCm = 21.0;
        public const double PageHeightCm = 29.7;
        public const double MarginCm = 2.0;
        public const double TextWidthCm = PageWidthCm - 2 * MarginCm;
        public const double MaxImageHeightCm = 20.0;
        public const double LabelColumnCm = 4.0;
        private const double ScreenDpi = 96.0;

        /// <summary>Rechnet Pixel (96 dpi) in cm um und verkleinert proportional, damit das Bild auf die Seite passt.</summary>
        public static void FitImageCm(int pixelWidth, int pixelHeight, out double widthCm, out double heightCm)
        {
            double w = pixelWidth / ScreenDpi * 2.54;
            double h = pixelHeight / ScreenDpi * 2.54;
            double scale = Math.Min(1.0, Math.Min(TextWidthCm / w, MaxImageHeightCm / h));
            widthCm = w * scale;
            heightCm = h * scale;
        }

        public static string SafeFileName(string baseName, int stepNumber)
        {
            if (string.IsNullOrWhiteSpace(baseName)) baseName = $"step_{stepNumber}";
            var sb = new System.Text.StringBuilder(baseName.Length);
            foreach (char c in baseName)
                sb.Append(char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_');
            return sb.ToString();
        }

        /// <summary>Entfernt Zeichen, die in XML nicht erlaubt sind (z. B. Steuerzeichen aus Fenstertiteln).</summary>
        public static string CleanXmlText(string? s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    sb.Append(c).Append(s[++i]);
                }
                else if (c == '\t' || c == '\n' || c == '\r' || (c >= 0x20 && c < 0xD800) || (c > 0xDFFF && c != 0xFFFE && c != 0xFFFF))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        /// <summary>Teilt Text in Zeilen (\r\n, \r oder \n).</summary>
        public static string[] SplitLines(string? text) =>
            (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }

    /// <summary>Hilfsfunktionen für PNG-Dateien ohne System.Drawing.</summary>
    public static class PngInfo
    {
        private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static bool IsPng(byte[]? data)
        {
            if (data == null || data.Length < 24) return false;
            for (int i = 0; i < Signature.Length; i++)
                if (data[i] != Signature[i]) return false;
            return true;
        }

        /// <summary>Liest Breite/Höhe aus dem IHDR-Block. Gibt false zurück, wenn die Daten kein gültiges PNG sind.</summary>
        public static bool TryGetSize(byte[]? data, out int width, out int height)
        {
            width = height = 0;
            if (!IsPng(data)) return false;
            width = ReadInt32BigEndian(data!, 16);
            height = ReadInt32BigEndian(data!, 20);
            return width > 0 && height > 0;
        }

        private static int ReadInt32BigEndian(byte[] d, int offset) =>
            (d[offset] << 24) | (d[offset + 1] << 16) | (d[offset + 2] << 8) | d[offset + 3];
    }
}
