using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Blockx.Models;

namespace Blockx.Services
{
    /// <summary>
    /// Liest die Einstellungsdatei so, dass eine kurz gesperrte oder beschädigte Datei nicht wie
    /// „erster Start“ aussieht – sonst würden die gespeicherten Blöcke gleich danach überschrieben.
    /// </summary>
    internal static class SettingsReader
    {
        public enum State
        {
            /// <summary>Datei gelesen.</summary>
            Ok,

            /// <summary>Es gibt noch keine Datei (erster Start).</summary>
            Missing,

            /// <summary>Datei vorhanden, aber dauerhaft gesperrt oder beschädigt.</summary>
            Unreadable
        }

        /// <param name="patience">So lange wird eine gesperrte Datei (Virenscanner, Sicherung) erneut versucht.</param>
        public static (State State, T? Value, Exception? Error) Read<T>(string file, JsonSerializerOptions options, TimeSpan patience)
            where T : class
        {
            var deadline = DateTime.UtcNow + patience;
            while (true)
            {
                try
                {
                    var value = JsonSerializer.Deserialize<T>(File.ReadAllText(file), options);
                    return value != null
                        ? (State.Ok, value, null)
                        : (State.Unreadable, null, new InvalidDataException("Die Datei enthält keine Einstellungen."));
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    return (State.Missing, null, null);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (DateTime.UtcNow >= deadline)
                        return (State.Unreadable, null, ex);
                    Thread.Sleep(100);
                }
                catch (Exception ex)
                {
                    return (State.Unreadable, null, ex); // beschädigt – Warten hilft nicht
                }
            }
        }

        /// <summary>Die Blöcke aus dem neuesten Snapshot, der welche enthält (sonst leer).</summary>
        public static List<BlockConfig> NewestBlocks(string snapshotDirectory, JsonSerializerOptions options) =>
            new LayoutSnapshots(snapshotDirectory, options).List()
                .FirstOrDefault(s => s.Blocks.Count > 0)?.Blocks ?? new List<BlockConfig>();
    }
}
