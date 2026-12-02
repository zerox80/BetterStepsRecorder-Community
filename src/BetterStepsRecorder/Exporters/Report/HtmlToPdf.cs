using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace BetterStepsRecorder.Exporters.Report
{
    /// <summary>
    /// Wandelt eine HTML-Datei mit einem Chromium-Browser im Hintergrund (headless) in ein PDF um.
    /// Unter Windows wird Microsoft Edge verwendet (seit Windows 10 vorinstalliert), alternativ Google Chrome.
    /// Es wird nichts installiert und kein Browserfenster geöffnet.
    /// </summary>
    public static class HtmlToPdf
    {
        /// <summary>Sucht Microsoft Edge bzw. Google Chrome. Gibt null zurück, wenn keiner gefunden wurde.</summary>
        public static string? FindBrowser()
        {
            foreach (string candidate in BrowserCandidates())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                        return candidate;
                }
                catch
                {
                    // ungültiger Pfad → nächsten Kandidaten prüfen
                }
            }
            return null;
        }

        private static IEnumerable<string> BrowserCandidates()
        {
            if (OperatingSystem.IsWindows())
            {
                foreach (string exe in new[] { "msedge.exe", "chrome.exe" })
                {
                    foreach (var path in AppPathsFromRegistry(exe))
                        yield return path;

                    string vendorPath = exe == "msedge.exe"
                        ? Path.Combine("Microsoft", "Edge", "Application", exe)
                        : Path.Combine("Google", "Chrome", "Application", exe);

                    foreach (var root in new[]
                    {
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    })
                    {
                        if (!string.IsNullOrEmpty(root))
                            yield return Path.Combine(root, vendorPath);
                    }
                }
            }
            else
            {
                // Für Tests unter Linux/macOS
                yield return "/usr/bin/microsoft-edge";
                yield return "/usr/bin/google-chrome";
                yield return "/usr/bin/chromium";
                yield return "/usr/bin/chromium-browser";
                yield return "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge";
                yield return "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
            }
        }

        private static IEnumerable<string> AppPathsFromRegistry(string exeName)
        {
            var results = new List<string>();
            if (!OperatingSystem.IsWindows()) return results;

            string subKey = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exeName}";
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                        using var key = baseKey.OpenSubKey(subKey);
                        if (key?.GetValue(null) is string value && !string.IsNullOrWhiteSpace(value))
                            results.Add(value.Trim().Trim('"'));
                    }
                    catch
                    {
                        // Registry nicht lesbar → ignorieren
                    }
                }
            }
            return results;
        }

        /// <summary>
        /// Druckt <paramref name="htmlPath"/> mit dem angegebenen Browser als PDF nach <paramref name="pdfPath"/>.
        /// Wirft eine Exception mit verständlicher Meldung, wenn das nicht klappt.
        /// </summary>
        public static void Convert(string browserExe, string htmlPath, string pdfPath, TimeSpan timeout)
        {
            string workId = Guid.NewGuid().ToString("N");
            string profileDir = Path.Combine(Path.GetTempPath(), "BSR_PDF_Profil_" + workId);
            string tempPdf = Path.Combine(Path.GetTempPath(), "BSR_PDF_" + workId + ".pdf");
            Directory.CreateDirectory(profileDir);

            var stderr = new StringBuilder();
            try
            {
                var psi = new ProcessStartInfo(browserExe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                // Eigenes, leeres Profil: läuft unabhängig von einem bereits geöffneten Browser.
                psi.ArgumentList.Add("--headless");
                psi.ArgumentList.Add("--disable-gpu");
                psi.ArgumentList.Add("--no-first-run");
                psi.ArgumentList.Add("--no-default-browser-check");
                psi.ArgumentList.Add("--disable-extensions");
                psi.ArgumentList.Add("--disable-sync");
                psi.ArgumentList.Add("--disable-background-networking");
                psi.ArgumentList.Add("--disable-component-update");
                psi.ArgumentList.Add("--run-all-compositor-stages-before-draw");
                psi.ArgumentList.Add("--user-data-dir=" + profileDir);
                psi.ArgumentList.Add("--no-pdf-header-footer");
                psi.ArgumentList.Add("--print-to-pdf-no-header"); // ältere Versionen
                psi.ArgumentList.Add("--print-to-pdf=" + tempPdf);
                if (!OperatingSystem.IsWindows() && Environment.UserName == "root")
                    psi.ArgumentList.Add("--no-sandbox");
                psi.ArgumentList.Add(new Uri(Path.GetFullPath(htmlPath)).AbsoluteUri);

                using (var process = new Process { StartInfo = psi })
                {
                    process.OutputDataReceived += (_, e) => Append(stderr, e.Data);
                    process.ErrorDataReceived += (_, e) => Append(stderr, e.Data);

                    if (!process.Start())
                        throw new InvalidOperationException("Der Browser für die PDF-Erstellung konnte nicht gestartet werden.");

                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    if (!process.WaitForExit((int)timeout.TotalMilliseconds))
                    {
                        try { process.Kill(entireProcessTree: true); } catch { /* ignorieren */ }
                        throw new TimeoutException("Die PDF-Erstellung hat zu lange gedauert und wurde abgebrochen.");
                    }
                    process.WaitForExit(); // Ausgabe vollständig einlesen
                }

                if (!File.Exists(tempPdf) || new FileInfo(tempPdf).Length == 0)
                {
                    string details = stderr.ToString().Trim();
                    throw new InvalidOperationException(
                        "Der Browser hat keine PDF-Datei erzeugt." +
                        (details.Length > 0 ? Environment.NewLine + Environment.NewLine + Tail(details, 600) : string.Empty));
                }

                string? targetDir = Path.GetDirectoryName(Path.GetFullPath(pdfPath));
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(tempPdf, pdfPath, overwrite: true);
            }
            finally
            {
                TryDelete(tempPdf);
                TryDeleteDirectory(profileDir);
            }
        }

        private static void Append(StringBuilder sb, string? line)
        {
            if (line == null) return;
            lock (sb)
            {
                if (sb.Length < 20000) sb.AppendLine(line);
            }
        }

        private static string Tail(string text, int maxLength) =>
            text.Length <= maxLength ? text : "…" + text.Substring(text.Length - maxLength);

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { /* ignorieren */ }
        }

        /// <summary>Löscht einen Ordner; versucht es mehrfach, weil Browser-Hilfsprozesse Dateien kurz sperren können.</summary>
        public static void TryDeleteDirectory(string path)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
                    return;
                }
                catch
                {
                    Thread.Sleep(300);
                }
            }
        }
    }
}
