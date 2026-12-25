using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>
    /// Erkennt andere Programme, die selbst über die Desktop-Symbole bestimmen (Stardock Fences).
    /// Es hängt sich in den Explorer ein und zeigt die Symbole, die es kennt, weiter an seinen
    /// eigenen Plätzen an – egal, wohin Blockx sie legt.
    /// </summary>
    internal static class DesktopRivals
    {
        /// <summary>Fremdes Produkt, hat mit Blockx nichts zu tun. Der Name steht nur hier, um es zu erkennen und vor dem Konflikt zu warnen.</summary>
        private const string ProductName = "Stardock Fences";

        internal sealed record Finding(string Name, bool Running, string Evidence);

        /// <summary>Ergebnis der letzten Suche (null = nichts gefunden oder noch nicht gesucht).</summary>
        internal static Finding? Current { get; private set; }

        /// <summary>Sucht im Hintergrund; das Ergebnis kommt auf dem UI-Thread an.</summary>
        internal static void DetectAsync(Action<Finding?> done)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            Task.Run(() =>
            {
                Finding? finding = null;
                try
                {
                    finding = Detect();
                }
                catch (Exception ex)
                {
                    Log.Error("Suche nach anderen Desktop-Programmen fehlgeschlagen", ex);
                }
                dispatcher?.BeginInvoke(() =>
                {
                    Current = finding;
                    done(finding);
                });
            });
        }

        private static bool IsOtherOrganizer(string? text) =>
            text != null && text.IndexOf("fences", StringComparison.OrdinalIgnoreCase) >= 0;

        private static Finding? Detect()
        {
            int self = Environment.ProcessId;

            // 1. eigener Prozess
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    if (process.Id != self && IsOtherOrganizer(process.ProcessName))
                        return new Finding(ProductName, true, $"Prozess „{process.ProcessName}“");
                }
            }

            // 2. läuft im Explorer selbst (eingebundene Bibliothek)
            foreach (var explorer in Process.GetProcessesByName("explorer"))
            {
                using (explorer)
                {
                    try
                    {
                        foreach (ProcessModule module in explorer.Modules)
                        {
                            if (IsOtherOrganizer(module.ModuleName))
                                return new Finding(ProductName, true, $"im Explorer geladen: {module.ModuleName}");
                        }
                    }
                    catch
                    {
                        // fremder Explorer (anderer Benutzer) – nicht zugänglich
                    }
                }
            }

            // 3. nur installiert
            foreach (var (hive, view) in new[]
                     {
                         (RegistryHive.LocalMachine, RegistryView.Registry64),
                         (RegistryHive.LocalMachine, RegistryView.Registry32),
                         (RegistryHive.CurrentUser, RegistryView.Default)
                     })
            {
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var uninstall = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (uninstall == null)
                        continue;
                    foreach (var name in uninstall.GetSubKeyNames())
                    {
                        using var entry = uninstall.OpenSubKey(name);
                        var displayName = entry?.GetValue("DisplayName") as string;
                        var publisher = entry?.GetValue("Publisher") as string;
                        if (IsOtherOrganizer(displayName)
                            && ((publisher?.IndexOf("Stardock", StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                                || displayName!.IndexOf("Stardock", StringComparison.OrdinalIgnoreCase) >= 0))
                            return new Finding(ProductName, false, $"installiert: {displayName}");
                    }
                }
                catch
                {
                    // Registry nicht lesbar – weiter
                }
            }
            return null;
        }
    }
}
