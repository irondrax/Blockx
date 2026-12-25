using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Blockx.Models;

namespace Blockx.Services
{
    /// <summary>Wie ein Snapshot entstanden ist.</summary>
    public enum SnapshotKind
    {
        Daily,
        Manual,
        BeforeRestore,
        BeforeRules
    }

    /// <summary>Ein gespeichertes Layout: alle Blöcke mit Position, Tabs, Dateien, Ansicht und Sortierung.</summary>
    public sealed class LayoutSnapshot
    {
        public DateTime Created { get; set; }
        public SnapshotKind Kind { get; set; }
        public List<BlockConfig> Blocks { get; set; } = new();

        /// <summary>Name dieser Liste bis Version 1.9: wird nur noch gelesen, nie geschrieben.</summary>
        [JsonPropertyName("Fences"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<BlockConfig>? BlocksBefore110
        {
            get => null;
            set
            {
                if (value == null || Blocks.Count > 0)
                    return;
                Blocks = value;
            }
        }

        [JsonIgnore]
        public string FilePath { get; set; } = "";

        [JsonIgnore]
        public int TabCount => Blocks.Sum(f => Math.Max(1, f.Tabs.Count));

        [JsonIgnore]
        public int FileCount => Blocks.Sum(f => f.Tabs.Sum(t => t.Items.Count));

        [JsonIgnore]
        public int FolderTabCount => Blocks.Sum(f => f.Tabs.Count(t => t.IsPortal));

        [JsonIgnore]
        public string KindText => Kind switch
        {
            SnapshotKind.Manual => "Manuell erstellt",
            SnapshotKind.BeforeRestore => "Vor dem Wiederherstellen",
            SnapshotKind.BeforeRules => "Vor dem Einsortieren nach Regeln",
            _ => "Täglicher Snapshot"
        };
    }

    /// <summary>
    /// Speichert Layout-Snapshots als JSON-Dateien (%APPDATA%\Blockx\Snapshots). Einmal am Tag entsteht
    /// automatisch einer – aber nur, wenn sich das Layout seit dem letzten Snapshot geändert hat.
    /// </summary>
    public sealed class LayoutSnapshots
    {
        public const int KeepDaily = 30;
        public const int KeepOthers = 20;

        private readonly string _directory;
        private readonly JsonSerializerOptions _options;

        public LayoutSnapshots(string directory, JsonSerializerOptions options)
        {
            _directory = directory;
            _options = options;
        }

        /// <summary>Alle Snapshots, neueste zuerst. Beschädigte Dateien werden übersprungen.</summary>
        public List<LayoutSnapshot> List()
        {
            var list = new List<LayoutSnapshot>();
            if (!Directory.Exists(_directory))
                return list;

            foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
            {
                try
                {
                    var snapshot = JsonSerializer.Deserialize<LayoutSnapshot>(File.ReadAllText(file), _options);
                    if (snapshot == null)
                        continue;
                    snapshot.FilePath = file;
                    foreach (var block in snapshot.Blocks)
                        block.EnsureTabs();
                    list.Add(snapshot);
                }
                catch (Exception ex)
                {
                    Log.Error($"Snapshot konnte nicht gelesen werden: {file}", ex);
                }
            }
            return list.OrderByDescending(s => s.Created).ToList();
        }

        /// <summary>Gibt es für diesen Tag schon einen täglichen Snapshot?</summary>
        public bool HasDaily(DateTime day) => File.Exists(Path.Combine(_directory, DailyFileName(day)));

        /// <summary>
        /// Legt einen Snapshot an. Mit <paramref name="skipIfUnchanged"/> wird nichts gespeichert, wenn
        /// das Layout genau dem neuesten Snapshot entspricht (dann ist das Ergebnis null).
        /// </summary>
        public LayoutSnapshot? Create(IEnumerable<BlockConfig> blocks, SnapshotKind kind, DateTime now, bool skipIfUnchanged)
        {
            var snapshot = new LayoutSnapshot { Created = now, Kind = kind, Blocks = CloneBlocks(blocks, _options) };

            if (skipIfUnchanged)
            {
                var latest = List().FirstOrDefault();
                if (latest != null && SameLayout(latest.Blocks, snapshot.Blocks))
                    return null;
            }

            Directory.CreateDirectory(_directory);
            string name = kind switch
            {
                SnapshotKind.Daily => DailyFileName(now),
                SnapshotKind.Manual => $"{now:yyyy-MM-dd_HHmmss}_manuell.json",
                SnapshotKind.BeforeRules => $"{now:yyyy-MM-dd_HHmmss}_vor-regeln.json",
                _ => $"{now:yyyy-MM-dd_HHmmss}_vor-wiederherstellen.json"
            };
            var path = Path.Combine(_directory, name);
            File.WriteAllText(path, JsonSerializer.Serialize(snapshot, _options));
            snapshot.FilePath = path;

            Prune();
            return snapshot;
        }

        public void Delete(LayoutSnapshot snapshot)
        {
            try
            {
                if (File.Exists(snapshot.FilePath))
                    File.Delete(snapshot.FilePath);
            }
            catch (Exception ex)
            {
                Log.Error($"Snapshot konnte nicht gelöscht werden: {snapshot.FilePath}", ex);
            }
        }

        /// <summary>Tiefe Kopie (über JSON), damit spätere Änderungen den Snapshot nicht verändern.</summary>
        public static List<BlockConfig> CloneBlocks(IEnumerable<BlockConfig> blocks, JsonSerializerOptions options)
        {
            var json = JsonSerializer.Serialize(blocks.ToList(), options);
            var copy = JsonSerializer.Deserialize<List<BlockConfig>>(json, options) ?? new List<BlockConfig>();
            foreach (var block in copy)
                block.EnsureTabs();
            return copy;
        }

        private bool SameLayout(List<BlockConfig> a, List<BlockConfig> b) =>
            JsonSerializer.Serialize(a, _options) == JsonSerializer.Serialize(b, _options);

        private static string DailyFileName(DateTime day) => $"{day:yyyy-MM-dd}_taeglich.json";

        /// <summary>Hebt die letzten 30 täglichen und 20 übrigen Snapshots auf, ältere werden gelöscht.</summary>
        private void Prune()
        {
            var all = List();
            var tooOld = all.Where(s => s.Kind == SnapshotKind.Daily).Skip(KeepDaily)
                .Concat(all.Where(s => s.Kind != SnapshotKind.Daily).Skip(KeepOthers));
            foreach (var snapshot in tooOld)
                Delete(snapshot);
        }
    }
}
