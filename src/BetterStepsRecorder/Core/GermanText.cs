using System;
using System.Collections.Generic;
using System.Globalization;

namespace BetterStepsRecorder
{
    /// <summary>
    /// Zentrale deutsche Texte und Formatierungen für Oberfläche und Exporte.
    /// Bewusst ohne Abhängigkeiten zu WinForms, damit die Klasse auch in Tests nutzbar ist.
    /// </summary>
    public static class GermanText
    {
        // ── Allgemeine Beschriftungen ────────────────────────────────────────
        public const string DefaultDocumentName = "Schrittaufzeichnung";
        public const string Step = "Schritt";
        public const string Steps = "Schritte";
        public const string Started = "Beginn";
        public const string Finished = "Ende";
        public const string Duration = "Gesamtdauer";
        public const string Summary = "Zusammenfassung";
        public const string Property = "Eigenschaft";
        public const string Value = "Wert";
        public const string Detail = "Detail";
        public const string Action = "Aktion";
        public const string Application = "Anwendung";
        public const string Window = "Fenster";
        public const string Element = "Element";
        public const string ElementType = "Elementtyp";
        public const string MousePosition = "Mausposition";
        public const string NoScreenshot = "Für diesen Schritt wurde kein Screenshot aufgenommen.";
        public const string GeneratedWith = "Erstellt mit";
        public const string ProjectUrl = "https://github.com/Mentaleak/BetterStepsRecorder";
        public const string ProductName = "Better Steps Recorder";

        // Feste Formate (unabhängig von den Windows-Regionseinstellungen)
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>"Erstellt am 27.11.2026, 14:05"</summary>
        public static string GeneratedOn(DateTime dt) => $"Erstellt am {FormatDateTime(dt)}";

        /// <summary>27.11.2026, 14:05</summary>
        public static string FormatDateTime(DateTime dt) => dt.ToString("dd.MM.yyyy, HH:mm", Invariant);

        /// <summary>27.11.2026, 14:05:33</summary>
        public static string FormatDateTimeWithSeconds(DateTime dt) => dt.ToString("dd.MM.yyyy, HH:mm:ss", Invariant);

        /// <summary>14:05:33</summary>
        public static string FormatTime(DateTime dt) => dt.ToString("HH:mm:ss", Invariant);

        /// <summary>Dauer im Format "1 h 02 min 03 s", "2 min 05 s" oder "7 s".</summary>
        public static string FormatDuration(TimeSpan ts)
        {
            if (ts < TimeSpan.Zero) ts = ts.Negate();
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours} h {ts.Minutes:D2} min {ts.Seconds:D2} s";
            if (ts.TotalMinutes >= 1)
                return $"{ts.Minutes} min {ts.Seconds:D2} s";
            return $"{ts.Seconds} s";
        }

        // ── Aktionen ─────────────────────────────────────────────────────────
        // Intern werden weiterhin die englischen Kennungen gespeichert ("Left Click" usw.),
        // damit bestehende .BSR-Dateien kompatibel bleiben. Angezeigt wird die deutsche Variante.
        public const string LeftClickId = "Left Click";
        public const string RightClickId = "Right Click";
        public const string DragId = "Drag";

        private static readonly Dictionary<string, string> ActionNames = new(StringComparer.OrdinalIgnoreCase)
        {
            [LeftClickId] = "Linksklick",
            [RightClickId] = "Rechtsklick",
            [DragId] = "Ziehen",
        };

        /// <summary>Übersetzt eine gespeicherte Aktionskennung (z. B. "Left Click") ins Deutsche.</summary>
        public static string ActionName(string? eventType)
        {
            if (string.IsNullOrWhiteSpace(eventType)) return string.Empty;
            return ActionNames.TryGetValue(eventType.Trim(), out var de) ? de : eventType;
        }

        // ── UI-Automation-Elementtypen ───────────────────────────────────────
        private static readonly Dictionary<string, string> ControlTypeNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppBar"] = "App-Leiste",
            ["Button"] = "Schaltfläche",
            ["Calendar"] = "Kalender",
            ["CheckBox"] = "Kontrollkästchen",
            ["ComboBox"] = "Kombinationsfeld",
            ["Custom"] = "Element",
            ["DataGrid"] = "Datentabelle",
            ["DataItem"] = "Datenelement",
            ["Document"] = "Dokument",
            ["Edit"] = "Eingabefeld",
            ["Group"] = "Gruppe",
            ["Header"] = "Kopfzeile",
            ["HeaderItem"] = "Spaltenkopf",
            ["Hyperlink"] = "Link",
            ["Image"] = "Bild",
            ["List"] = "Liste",
            ["ListItem"] = "Listeneintrag",
            ["Menu"] = "Menü",
            ["MenuBar"] = "Menüleiste",
            ["MenuItem"] = "Menüeintrag",
            ["Pane"] = "Bereich",
            ["ProgressBar"] = "Fortschrittsanzeige",
            ["RadioButton"] = "Optionsfeld",
            ["ScrollBar"] = "Bildlaufleiste",
            ["SemanticZoom"] = "Zoombereich",
            ["Separator"] = "Trennlinie",
            ["Slider"] = "Schieberegler",
            ["Spinner"] = "Drehfeld",
            ["SplitButton"] = "Split-Schaltfläche",
            ["StatusBar"] = "Statusleiste",
            ["Tab"] = "Registerkarten",
            ["TabItem"] = "Registerkarte",
            ["Table"] = "Tabelle",
            ["Text"] = "Text",
            ["Thumb"] = "Ziehpunkt",
            ["TitleBar"] = "Titelleiste",
            ["ToolBar"] = "Symbolleiste",
            ["ToolTip"] = "QuickInfo",
            ["Tree"] = "Strukturansicht",
            ["TreeItem"] = "Strukturelement",
            ["Window"] = "Fenster",
        };

        /// <summary>Übersetzt einen UI-Automation-Typ (z. B. "Button") ins Deutsche.</summary>
        public static string ControlTypeName(string? controlType)
        {
            if (string.IsNullOrWhiteSpace(controlType)) return string.Empty;
            return ControlTypeNames.TryGetValue(controlType.Trim(), out var de) ? de : controlType;
        }

        // ── Automatisch erzeugte Schrittbeschreibungen ──────────────────────
        /// <summary>z. B. "In explorer: Linksklick auf Schaltfläche „Speichern“"</summary>
        public static string ClickStepText(string? appName, string? eventType, string? controlType, string? elementName)
        {
            string target = DescribeTarget(controlType, elementName);
            string text = $"{AppPrefix(appName)}{ActionName(eventType)}";
            return string.IsNullOrEmpty(target) ? text : $"{text} auf {target}";
        }

        /// <summary>z. B. "In explorer: Ziehen auf Listeneintrag „Dokumente“"</summary>
        public static string DragStepText(string? appName, string? controlType, string? elementName)
        {
            return $"{AppPrefix(appName)}Ziehen auf {DescribeTarget(controlType, elementName)}";
        }

        /// <summary>z. B. "In explorer: Ziehen von (10,20) nach (300,400)"</summary>
        public static string DragStepText(string? appName, int fromX, int fromY, int toX, int toY)
        {
            return $"{AppPrefix(appName)}Ziehen von ({fromX},{fromY}) nach ({toX},{toY})";
        }

        private static string AppPrefix(string? appName) =>
            string.IsNullOrWhiteSpace(appName) ? string.Empty : $"In {appName}: ";

        private static string DescribeTarget(string? controlType, string? elementName)
        {
            string type = ControlTypeName(controlType);
            string name = string.IsNullOrWhiteSpace(elementName) ? string.Empty : $"„{elementName.Trim()}“";
            return $"{type} {name}".Trim();
        }
    }
}
