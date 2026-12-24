using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>Eine neue Version, die auf GitHub bereitsteht.</summary>
    public sealed record UpdateInfo(Version Version, string Tag, string Notes, string DownloadUrl, long Size, string? Sha256, string PageUrl);

    /// <summary>
    /// Sucht neue Versionen über die GitHub-Releases des Blockx-Repositories, lädt die neue
    /// Blockx.exe herunter, prüft sie und tauscht die laufende Datei aus.
    /// </summary>
    public static class Updater
    {
        private const string Owner = "irondrax";
        private const string Repository = "Blockx";
        private const string AssetName = "Blockx.exe";

        /// <summary>
        /// AppId der Installationsdatei (installer/Blockx.iss) – beide müssen gleich bleiben. Inno Setup legt den
        /// Eintrag unter Apps als „{AppId}_is1“ an.
        /// </summary>
        private const string InstallerUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{A61F2CCC-BF21-411B-AE7C-0F3F0304C5E5}_is1";
        private const string AfterUpdateArgument = "--after-update";

        /// <summary>Projektseite auf GitHub (Einstellungen → Info).</summary>
        public static string ProjectPage => $"https://github.com/{Owner}/{Repository}";

        public static string ReleasesPage => $"{ProjectPage}/releases";

        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Blockx-Updater", CurrentVersion.ToString(3)));
            return client;
        }

        /// <summary>Version der laufenden Blockx.exe.</summary>
        public static Version CurrentVersion
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        /// <summary>Pfad der laufenden Blockx.exe.</summary>
        public static string ExecutablePath => Environment.ProcessPath ?? "";

        /// <summary>
        /// Automatische Updates gehen nur mit der einzelnen Blockx.exe (nicht beim Start aus Visual Studio
        /// oder mit „dotnet run“, dann liegt neben der .exe eine Blockx.dll).
        /// </summary>
        public static bool CanUpdateInPlace =>
            ExecutablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && !File.Exists(Path.Combine(AppContext.BaseDirectory, "Blockx.dll"));

        // =====================================================================
        //  Suchen
        // =====================================================================

        /// <summary>Fragt die neueste veröffentlichte Version ab. null = Blockx ist aktuell.</summary>
        public static async Task<UpdateInfo?> CheckAsync(CancellationToken cancel = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null; // noch keine Version veröffentlicht
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancel).ConfigureAwait(false);
            var root = json.RootElement;

            var tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!TryParseVersion(tag, out var version) || version <= CurrentVersion)
                return null;

            var asset = root.GetProperty("assets").EnumerateArray()
                .FirstOrDefault(a => string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase));
            if (asset.ValueKind != JsonValueKind.Object)
                return null; // Release ohne Blockx.exe

            string? sha256 = null;
            if (asset.TryGetProperty("digest", out var digest) && digest.GetString() is string d
                && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                sha256 = d["sha256:".Length..];

            return new UpdateInfo(
                version,
                tag,
                root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                asset.GetProperty("browser_download_url").GetString() ?? "",
                asset.GetProperty("size").GetInt64(),
                sha256,
                root.TryGetProperty("html_url", out var page) ? page.GetString() ?? ReleasesPage : ReleasesPage);
        }

        private static bool TryParseVersion(string tag, out Version version)
        {
            var text = tag.Trim().TrimStart('v', 'V');
            int dash = text.IndexOf('-');
            if (dash >= 0)
                text = text[..dash];
            if (Version.TryParse(text, out var parsed))
            {
                version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
                return true;
            }
            version = new Version(0, 0, 0);
            return false;
        }

        // =====================================================================
        //  Installieren
        // =====================================================================

        /// <summary>
        /// Lädt die neue Version herunter, prüft sie und ersetzt die laufende Blockx.exe.
        /// Danach muss <see cref="RestartIntoNewVersion"/> aufgerufen werden.
        /// </summary>
        /// <param name="progress">Fortschritt 0 – 1.</param>
        public static async Task DownloadAndReplaceAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancel = default)
        {
            if (!CanUpdateInPlace)
                throw new InvalidOperationException("Automatische Updates sind nur mit der einzelnen Blockx.exe möglich.");

            var exe = ExecutablePath;
            var folder = Path.GetDirectoryName(exe) ?? throw new InvalidOperationException("Programmordner unbekannt.");
            var newFile = Path.Combine(folder, "Blockx.exe.new");
            var oldFile = Path.Combine(folder, "Blockx.exe.old");

            try
            {
                // 1. Herunterladen (direkt in den Programmordner – prüft gleich die Schreibrechte)
                using (var response = await Http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ?? update.Size;
                    await using var source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                    await using var target = new FileStream(newFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    var buffer = new byte[81920];
                    long received = 0;
                    int read;
                    while ((read = await ReadWithTimeoutAsync(source, buffer, cancel).ConfigureAwait(false)) > 0)
                    {
                        await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                        received += read;
                        if (total > 0)
                            progress?.Report(Math.Min(1.0, (double)received / total));
                    }
                }

                // 2. Prüfen
                Verify(newFile, update);

                // 3. Austauschen: eine laufende .exe darf umbenannt, aber nicht überschrieben werden
                if (File.Exists(oldFile))
                    File.Delete(oldFile);
                File.Move(exe, oldFile);
                try
                {
                    File.Move(newFile, exe);
                }
                catch
                {
                    File.Move(oldFile, exe); // zurückrollen
                    throw;
                }
            }
            catch
            {
                TryDelete(newFile);
                throw;
            }

            UpdateInstalledVersion(folder, update.Version);
        }

        /// <summary>Liest das nächste Stück. Kommt eine Minute lang nichts, ist die Verbindung hängen geblieben.</summary>
        private static async Task<int> ReadWithTimeoutAsync(Stream source, byte[] buffer, CancellationToken cancel)
        {
            using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stalled.CancelAfter(TimeSpan.FromMinutes(1));
            try
            {
                return await source.ReadAsync(buffer, stalled.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
            {
                throw new IOException("Die Verbindung zu GitHub ist hängen geblieben.");
            }
        }

        /// <summary>
        /// Mit der Installationsdatei installiert? Dann unter Windows → Apps die neue Version anzeigen.
        /// </summary>
        private static void UpdateInstalledVersion(string folder, Version version)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(InstallerUninstallKey, writable: true);
                if (key?.GetValue("InstallLocation") is not string location)
                    return;
                if (!string.Equals(Path.GetFullPath(location).TrimEnd('\\'), Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return;
                key.SetValue("DisplayVersion", version.ToString(3));
            }
            catch (Exception ex)
            {
                Log.Error("Version unter Apps konnte nicht aktualisiert werden", ex);
            }
        }

        private static void Verify(string file, UpdateInfo update)
        {
            var info = new FileInfo(file);
            if (update.Size > 0 && info.Length != update.Size)
                throw new InvalidDataException("Der Download ist unvollständig.");

            using (var stream = File.OpenRead(file))
            {
                // Windows-Programm? (beginnt mit „MZ“)
                if (stream.ReadByte() != 'M' || stream.ReadByte() != 'Z')
                    throw new InvalidDataException("Die heruntergeladene Datei ist kein Windows-Programm.");

                if (update.Sha256 != null)
                {
                    stream.Position = 0;
                    var hash = Convert.ToHexString(SHA256.HashData(stream));
                    if (!string.Equals(hash, update.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Die Prüfsumme der heruntergeladenen Datei stimmt nicht.");
                }
            }
        }

        /// <summary>Startet die neue Blockx.exe; sie wartet, bis diese Instanz beendet ist.</summary>
        public static void RestartIntoNewVersion()
        {
            Process.Start(new ProcessStartInfo(ExecutablePath)
            {
                UseShellExecute = false,
                Arguments = $"{AfterUpdateArgument} {Environment.ProcessId}",
                WorkingDirectory = Path.GetDirectoryName(ExecutablePath) ?? ""
            })?.Dispose();
        }

        // =====================================================================
        //  Nach dem Update (in der neuen Version)
        // =====================================================================

        /// <summary>
        /// Wurde Blockx gerade vom Updater gestartet? Dann auf das Ende der alten Version warten
        /// und deren Datei aufräumen.
        /// </summary>
        /// <returns>true, wenn dies der erste Start nach einem Update ist.</returns>
        public static bool HandleStartupArguments(string[] args)
        {
            int index = Array.IndexOf(args, AfterUpdateArgument);
            if (index < 0)
                return false;

            if (index + 1 < args.Length && int.TryParse(args[index + 1], out int pid))
            {
                try
                {
                    using var old = Process.GetProcessById(pid);
                    old.WaitForExit(15000);
                }
                catch (ArgumentException)
                {
                    // alte Version ist schon beendet
                }
                catch (Exception ex)
                {
                    Log.Error("Warten auf die alte Version fehlgeschlagen", ex);
                }
            }
            CleanUpOldFiles();
            return true;
        }

        /// <summary>Entfernt Reste eines früheren Updates.</summary>
        public static void CleanUpOldFiles()
        {
            var folder = Path.GetDirectoryName(ExecutablePath);
            if (folder == null)
                return;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (TryDelete(Path.Combine(folder, "Blockx.exe.old")))
                    break;
                Thread.Sleep(300);
            }
            TryDelete(Path.Combine(folder, "Blockx.exe.new"));
        }

        private static bool TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
