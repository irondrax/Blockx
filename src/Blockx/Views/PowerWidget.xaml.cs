using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Blockx.Models;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>
    /// Energie-Widget eines Widget-Blocks: Laufzeit, Energieplan (Klick) und Ruhezustand, Neustart,
    /// Herunterfahren (Doppelklick). Arbeitet nur, solange es sichtbar ist.
    /// </summary>
    public partial class PowerWidget : UserControl
    {
        private readonly BlockTab _tab;
        private readonly Action _save;
        private readonly DispatcherTimer _uptimeTimer = new();
        private readonly Dictionary<string, ToggleButton> _tiles;
        private Dictionary<string, PowerPlan> _plans = new();
        private PowerPlanWatcher? _watcher;
        private Guid? _requested;
        private bool _switching;
        private object? _armed;
        private bool _canHibernate = true;

        public PowerWidget(BlockTab tab, Action save)
        {
            _tab = tab;
            _save = save;
            InitializeComponent();
            _tiles = new Dictionary<string, ToggleButton>
            {
                [PowerPlanMap.Absent] = AbsentTile,
                [PowerPlanMap.Minimum] = MinimumTile,
                [PowerPlanMap.Balanced] = BalancedTile,
                [PowerPlanMap.Maximum] = MaximumTile
            };
            _uptimeTimer.Tick += (_, _) => UpdateUptime();
            IsVisibleChanged += (_, _) =>
            {
                if (IsVisible)
                    Start();
                else
                    Stop();
            };
        }

        private void Start()
        {
            UpdateUptime();
            _uptimeTimer.Start();
            _canHibernate = PowerActions.CanHibernate();
            SleepTile.Content = _canHibernate ? "Ruhezustand" : "Energie sparen";

            if (_watcher == null)
            {
                try
                {
                    _watcher = new PowerPlanWatcher(() => Dispatcher.BeginInvoke(UpdatePlans));
                }
                catch (Exception ex)
                {
                    Log.Error("Energieplan kann nicht überwacht werden", ex);
                }
            }
            UpdatePlans(); // nach dem Anmelden der Überwachung, damit kein Wechsel dazwischen verloren geht
        }

        /// <summary>Hält Uhr und Überwachung an (ausgeblendet oder geschlossen).</summary>
        public void Stop()
        {
            _uptimeTimer.Stop();
            _watcher?.Dispose();
            _watcher = null;
        }

        // ---------- Laufzeit ----------

        private void UpdateUptime()
        {
            long ticks = Environment.TickCount64;
            UptimeLabel.Text = "Laufzeit  " + UptimeText.Format(TimeSpan.FromMilliseconds(ticks));
            // genau zur nächsten vollen Minute wieder
            _uptimeTimer.Interval = TimeSpan.FromMilliseconds(60000 - ticks % 60000 + 50);
        }

        // ---------- Energieplan ----------

        private void UpdatePlans()
        {
            if (_switching)
                return; // wird nach dem Umschalten nachgeholt
            try
            {
                _plans = PowerPlanMap.Resolve(PowerPlans.List(), _tab.PowerPlans);
                ShowActive(PowerPlans.Active());
            }
            catch (Exception ex)
            {
                Log.Error("Energiepläne konnten nicht gelesen werden", ex);
            }
        }

        private void ShowActive(Guid? active)
        {
            foreach (var (level, tile) in _tiles)
            {
                bool known = _plans.TryGetValue(level, out var plan);
                tile.IsEnabled = known;
                tile.IsChecked = known && plan!.Id == active;
                tile.ToolTip = known
                    ? $"Energieplan „{plan!.Name}“"
                    : "Kein passender Energieplan gefunden.\nRechtsklick → Energiepläne: einen Plan zuordnen.";
            }
        }

        private async void PlanTile_Click(object sender, RoutedEventArgs e)
        {
            Guid? id = null;
            foreach (var (level, tile) in _tiles)
            {
                if (ReferenceEquals(tile, sender) && _plans.TryGetValue(level, out var plan))
                    id = plan.Id;
            }
            if (id == null)
                return;

            ShowActive(id); // Strich sofort umsetzen, Windows braucht einen Moment
            _requested = id;
            if (_switching)
                return; // der laufende Wechsel übernimmt den neuesten Wunsch

            _switching = true;
            Exception? error = null;
            while (_requested is { } next)
            {
                _requested = null;
                error = null;
                try
                {
                    await Task.Run(() => PowerPlans.Activate(next));
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            }
            _switching = false;
            UpdatePlans();
            if (error != null)
                ReportError("Der Energieplan konnte nicht gewechselt werden.", error);
        }

        // ---------- Ruhezustand, Neustart, Herunterfahren ----------

        /// <summary>
        /// Ein Befehl zählt nur als Doppelklick. Ausgelöst wird er erst beim Loslassen: Sonst könnte das Loslassen
        /// der Maustaste den PC gleich wieder aufwecken, und Wegziehen bricht noch ab.
        /// </summary>
        private void CommandTile_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            _armed = e.ClickCount == 2 ? sender : null;

        private async void CommandTile_Click(object sender, RoutedEventArgs e)
        {
            bool run = ReferenceEquals(_armed, sender);
            _armed = null;
            if (!run)
                return;

            try
            {
                if (ReferenceEquals(sender, SleepTile))
                    await PowerActions.SleepAsync(_canHibernate);
                else if (ReferenceEquals(sender, RestartTile))
                    await PowerActions.RestartAsync();
                else
                    await PowerActions.ShutDownAsync();
            }
            catch (Exception ex)
            {
                ReportError($"„{((Button)sender).Content}“ hat nicht funktioniert.", ex);
            }
        }

        private static void ReportError(string text, Exception ex)
        {
            Log.Error(text, ex);
            Dialogs.Show(null, $"{text}\n\n{ex.Message}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // ---------- Menü ----------

        /// <summary>Einträge des Widgets für das Block-Menü: Pläne zuordnen, Energieoptionen von Windows.</summary>
        public void AddMenuEntries(ItemCollection items)
        {
            var root = new MenuItem { Header = "Energiepläne" };
            try
            {
                var plans = PowerPlans.List();
                foreach (var level in PowerPlanMap.Levels)
                {
                    Guid? chosen = _tab.PowerPlans != null && _tab.PowerPlans.TryGetValue(level.Key, out var id) ? id : null;
                    var entry = new MenuItem { Header = level.Title };
                    entry.Items.Add(PlanEntry("Automatisch zuordnen", level.Key, null, chosen == null));
                    entry.Items.Add(new Separator());
                    foreach (var plan in plans)
                        entry.Items.Add(PlanEntry(plan.Name, level.Key, plan.Id, chosen == plan.Id));
                    root.Items.Add(entry);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Energiepläne konnten nicht gelesen werden", ex);
                root.IsEnabled = false;
            }
            items.Add(root);

            var options = new MenuItem { Header = "Energieoptionen öffnen" };
            options.Click += (_, _) =>
            {
                try
                {
                    PowerActions.OpenOptions();
                }
                catch (Exception ex)
                {
                    ReportError("Die Energieoptionen ließen sich nicht öffnen.", ex);
                }
            };
            items.Add(options);
        }

        private MenuItem PlanEntry(string text, string level, Guid? id, bool isChosen)
        {
            // Unterstrich im Plan-Namen ist kein Tastenkürzel
            var entry = new MenuItem { Header = text.Replace("_", "__"), IsCheckable = true, IsChecked = isChosen };
            entry.Click += (_, _) =>
            {
                var chosen = _tab.PowerPlans ?? new Dictionary<string, Guid>();
                if (id is { } plan)
                    chosen[level] = plan;
                else
                    chosen.Remove(level);
                _tab.PowerPlans = chosen.Count > 0 ? chosen : null;
                _save();
                UpdatePlans();
            };
            return entry;
        }
    }
}
