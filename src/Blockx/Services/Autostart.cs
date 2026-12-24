using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>
    /// Start mit Windows. Bevorzugt über eine geplante Aufgabe „Blockx“ mit Anmelde-Trigger für den
    /// angemeldeten Benutzer: Die startet sofort nach der Anmeldung. Einträge unter
    /// HKCU\…\CurrentVersion\Run startet Windows dagegen absichtlich verzögert und nacheinander.
    /// Lehnt Windows die Aufgabe ab, bleibt der Run-Eintrag als Rückfallebene.
    /// </summary>
    public static class Autostart
    {
        /// <summary>Kennzeichnet einen Start durch den Autostart (zweite Instanz endet dann still).</summary>
        public const string AutostartArgument = "--autostart";
        /// <summary>Für den Installer: Autostart einrichten bzw. entfernen, ohne Blockx zu starten.</summary>
        public const string EnableArgument = "--enable-autostart";
        public const string DisableArgument = "--disable-autostart";

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Blockx";
        private const string TaskName = "Blockx";
        private const string TaskNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        /// <summary>
        /// Priorität der Aufgabe: 2 = „Höher als normal“ (auch für Datenträger und Speicher). Bei der Anmeldung
        /// laden viele Programme gleichzeitig – so kommt Blockx schneller durch. Nach dem Start setzt sich
        /// Blockx selbst auf normal zurück (App.FinishStartup).
        /// </summary>
        internal const string TaskPriority = "2";

        private const int TaskCreateOrUpdate = 6;
        private const int TaskLogonInteractiveToken = 3;

        private static string ExePath => Environment.ProcessPath ?? "";

        private static string RunCommand => $"\"{ExePath}\" {AutostartArgument}";

        /// <summary>Wertet die Installer-Schalter aus. true = erledigt, Blockx soll sich gleich wieder beenden.</summary>
        public static bool HandleCommandLine(string[] args)
        {
            if (args.Contains(EnableArgument, StringComparer.OrdinalIgnoreCase))
            {
                SetEnabled(true);
                return true;
            }
            if (args.Contains(DisableArgument, StringComparer.OrdinalIgnoreCase))
            {
                SetEnabled(false);
                return true;
            }
            return false;
        }

        /// <summary>Startet Blockx mit Windows? Fragt die Aufgabenplanung – nicht auf dem UI-Thread aufrufen.</summary>
        public static bool IsEnabled
        {
            get
            {
                var xml = TaskXml();
                var command = xml == null ? null : CommandFromTaskXml(xml);
                if (command != null && SamePath(command, ExePath) && !IsDisabled(xml!))
                    return true;
                return RunValuePointsHere(out _);
            }
        }

        public static void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                if (TryRegisterTask(out var error))
                {
                    DeleteRunValue();
                    return;
                }
                Log.Error("Autostart über die Aufgabenplanung nicht möglich – Blockx startet über den Run-Eintrag (verzögert)", error);
                WriteRunValue();
            }
            else
            {
                DeleteTask();
                DeleteRunValue();
            }
        }

        /// <summary>
        /// Stellt einen alten Run-Eintrag auf die Aufgabe um und führt die Aufgabe einem verschobenen
        /// Programm nach. Läuft im Hintergrund nach dem Start.
        /// </summary>
        public static void Migrate()
        {
            try
            {
                if (RunValuePointsHere(out bool hasArgument))
                {
                    // Mit --autostart = schon als Rückfallebene geschrieben: nicht bei jedem Start erneut versuchen
                    if (hasArgument)
                        return;
                    if (TryRegisterTask(out var error))
                        DeleteRunValue();
                    else
                    {
                        Log.Error("Autostart über die Aufgabenplanung nicht möglich – Blockx startet weiter über den Run-Eintrag (verzögert)", error);
                        WriteRunValue();
                    }
                    return;
                }

                var xml = TaskXml();
                if (xml == null)
                    return;
                var command = CommandFromTaskXml(xml);
                if (command == null)
                    return;
                if (SamePath(command, ExePath))
                {
                    // Aufgabe einer älteren Version (andere Einstellungen, z. B. Priorität): neu eintragen
                    if (NeedsUpdate(xml) && !TryRegisterTask(out var error))
                        Log.Error("Autostart-Aufgabe konnte nicht aktualisiert werden", error);
                }
                else if (!File.Exists(command))
                {
                    // Aufgabe zeigt auf eine Blockx.exe, die es nicht mehr gibt (Programm verschoben)
                    TryRegisterTask(out _);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Autostart konnte nicht umgestellt werden", ex);
            }
        }

        // =====================================================================
        //  Geplante Aufgabe
        // =====================================================================

        /// <summary>Aufgaben-XML: Start bei Anmeldung dieses Benutzers, erhöhte Priorität, ohne Zeitlimit.</summary>
        internal static string BuildTaskXml(string exePath, string userId)
        {
            XNamespace ns = TaskNamespace;
            var doc = new XDocument(
                new XElement(ns + "Task", new XAttribute("version", "1.2"),
                    new XElement(ns + "RegistrationInfo",
                        new XElement(ns + "Description", "Startet Blockx nach der Anmeldung.")),
                    new XElement(ns + "Triggers",
                        new XElement(ns + "LogonTrigger",
                            new XElement(ns + "Enabled", "true"),
                            new XElement(ns + "UserId", userId))),
                    new XElement(ns + "Principals",
                        new XElement(ns + "Principal", new XAttribute("id", "Author"),
                            new XElement(ns + "UserId", userId),
                            new XElement(ns + "LogonType", "InteractiveToken"),
                            new XElement(ns + "RunLevel", "LeastPrivilege"))),
                    new XElement(ns + "Settings",
                        new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                        new XElement(ns + "DisallowStartIfOnBatteries", "false"),
                        new XElement(ns + "StopIfGoingOnBatteries", "false"),
                        new XElement(ns + "AllowHardTerminate", "false"),
                        new XElement(ns + "StartWhenAvailable", "false"),
                        new XElement(ns + "RunOnlyIfNetworkAvailable", "false"),
                        new XElement(ns + "IdleSettings",
                            new XElement(ns + "StopOnIdleEnd", "false"),
                            new XElement(ns + "RestartOnIdle", "false")),
                        new XElement(ns + "AllowStartOnDemand", "true"),
                        new XElement(ns + "Enabled", "true"),
                        new XElement(ns + "Hidden", "false"),
                        new XElement(ns + "RunOnlyIfIdle", "false"),
                        new XElement(ns + "WakeToRun", "false"),
                        new XElement(ns + "ExecutionTimeLimit", "PT0S"),
                        new XElement(ns + "Priority", TaskPriority)),
                    new XElement(ns + "Actions", new XAttribute("Context", "Author"),
                        new XElement(ns + "Exec",
                            new XElement(ns + "Command", exePath),
                            new XElement(ns + "Arguments", AutostartArgument),
                            FolderOf(exePath) is { Length: > 0 } folder ? new XElement(ns + "WorkingDirectory", folder) : null))));
            return doc.ToString(SaveOptions.DisableFormatting);
        }

        private static string FolderOf(string path)
        {
            int slash = path.LastIndexOfAny(new[] { '\\', '/' });
            return slash > 0 ? path[..slash] : "";
        }

        /// <summary>Programmpfad und Priorität aus einem Aufgaben-XML (null, wenn nicht lesbar bzw. nicht angegeben).</summary>
        internal static (string? Command, string? Priority) TaskSettingsFromXml(string xml)
        {
            try
            {
                XNamespace ns = TaskNamespace;
                var doc = XDocument.Parse(xml);
                var command = doc.Descendants(ns + "Exec").Elements(ns + "Command").FirstOrDefault()?.Value;
                var priority = doc.Descendants(ns + "Settings").Elements(ns + "Priority").FirstOrDefault()?.Value.Trim();
                return (string.IsNullOrWhiteSpace(command) ? null : command.Trim().Trim('"'),
                        string.IsNullOrEmpty(priority) ? null : priority);
            }
            catch
            {
                return (null, null);
            }
        }

        /// <summary>Programmpfad aus einem Aufgaben-XML (null, wenn keiner drinsteht).</summary>
        internal static string? CommandFromTaskXml(string xml) => TaskSettingsFromXml(xml).Command;

        /// <summary>Stammt die Aufgabe von einer älteren Version (andere Priorität)?</summary>
        internal static bool NeedsUpdate(string xml) => TaskSettingsFromXml(xml).Priority != TaskPriority;

        /// <summary>Hat jemand die Aufgabe in der Aufgabenplanung deaktiviert? Dann startet Blockx nicht mit Windows.</summary>
        internal static bool IsDisabled(string xml)
        {
            try
            {
                XNamespace ns = TaskNamespace;
                var enabled = XDocument.Parse(xml).Root?.Element(ns + "Settings")?.Element(ns + "Enabled")?.Value.Trim();
                return enabled is "false" or "0";
            }
            catch
            {
                return false;
            }
        }

        private static bool TryRegisterTask(out Exception? error)
        {
            error = null;
            dynamic? service = null;
            try
            {
                var user = WindowsIdentity.GetCurrent().User?.Value
                           ?? throw new InvalidOperationException("Benutzerkennung nicht verfügbar");
                service = CreateService();
                dynamic folder = service.GetFolder(@"\");
                folder.RegisterTask(TaskName, BuildTaskXml(ExePath, user), TaskCreateOrUpdate, null, null, TaskLogonInteractiveToken, null);
                return true;
            }
            catch (Exception ex)
            {
                error = ex;
                return false;
            }
            finally
            {
                Release(service);
            }
        }

        /// <summary>XML der vorhandenen Aufgabe „Blockx“ (null = keine Aufgabe).</summary>
        private static string? TaskXml()
        {
            dynamic? service = null;
            try
            {
                service = CreateService();
                dynamic folder = service.GetFolder(@"\");
                dynamic task = folder.GetTask(TaskName);
                return (string)task.Xml;
            }
            catch
            {
                return null; // keine Aufgabe oder Aufgabenplanung nicht erreichbar
            }
            finally
            {
                Release(service);
            }
        }

        private static void DeleteTask()
        {
            dynamic? service = null;
            try
            {
                service = CreateService();
                dynamic folder = service.GetFolder(@"\");
                folder.DeleteTask(TaskName, 0);
            }
            catch (Exception ex) when (IsNotFound(ex))
            {
                // Aufgabe gibt es nicht
            }
            catch (Exception ex)
            {
                Log.Error("Autostart-Aufgabe konnte nicht entfernt werden", ex);
            }
            finally
            {
                Release(service);
            }
        }

        private static bool IsNotFound(Exception ex) =>
            ex.HResult == unchecked((int)0x80070002) || ex.InnerException?.HResult == unchecked((int)0x80070002);

        private static dynamic CreateService()
        {
            var type = Type.GetTypeFromProgID("Schedule.Service")
                       ?? throw new InvalidOperationException("Aufgabenplanung nicht verfügbar");
            dynamic service = Activator.CreateInstance(type)!;
            service.Connect();
            return service;
        }

        private static void Release(object? com)
        {
            try
            {
                if (com != null && Marshal.IsComObject(com))
                    Marshal.ReleaseComObject(com);
            }
            catch
            {
                // egal
            }
        }

        // =====================================================================
        //  Run-Eintrag (Rückfallebene und alte Versionen)
        // =====================================================================

        /// <summary>Zeigt der Run-Eintrag auf diese Blockx.exe? hasArgument: mit --autostart geschrieben.</summary>
        private static bool RunValuePointsHere(out bool hasArgument)
        {
            hasArgument = false;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                if (key?.GetValue(ValueName) is not string value)
                    return false;
                var (path, arguments) = SplitCommand(value);
                hasArgument = arguments.Contains(AutostartArgument, StringComparison.OrdinalIgnoreCase);
                return SamePath(path, ExePath);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Teilt "C:\…\Blockx.exe" --autostart in Pfad und Argumente.</summary>
        internal static (string Path, string Arguments) SplitCommand(string command)
        {
            command = command.Trim();
            if (command.StartsWith('"'))
            {
                int end = command.IndexOf('"', 1);
                if (end > 0)
                    return (command[1..end], command[(end + 1)..].Trim());
                return (command.Trim('"'), "");
            }
            int space = command.IndexOf(' ');
            return space < 0 ? (command, "") : (command[..space], command[(space + 1)..].Trim());
        }

        private static bool SamePath(string a, string b)
        {
            try
            {
                return a.Length > 0 && b.Length > 0
                       && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void WriteRunValue()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(ValueName, RunCommand);
            }
            catch (Exception ex)
            {
                Log.Error("Autostart konnte nicht eingetragen werden", ex);
            }
        }

        private static void DeleteRunValue()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            catch (Exception ex)
            {
                Log.Error("Autostart-Eintrag konnte nicht entfernt werden", ex);
            }
        }
    }
}
