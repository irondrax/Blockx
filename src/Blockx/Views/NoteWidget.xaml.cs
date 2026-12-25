using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>Notiz-Widget eines Widget-Blocks: freier Text, der beim Schreiben von selbst gespeichert wird.</summary>
    public partial class NoteWidget : UserControl
    {
        internal static readonly NoteStore Store = new(Path.Combine(SettingsStore.DataDirectory, "Notizen"));

        private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(600);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

        private readonly string _id;
        private readonly DispatcherTimer _timer = new();
        private bool _loaded, _dirty, _failed;

        public NoteWidget(string id)
        {
            _id = id;
            InitializeComponent();
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                if (_loaded)
                    Save();
                else
                    Load();
            };
            Load();
        }

        /// <summary>Wird gerade geschrieben? Dann verdeckt der Privatmodus den Text nicht.</summary>
        public bool IsEditing => Editor.IsKeyboardFocused;

        /// <summary>Das Fenster wird geschlossen: Ungespeichertes sofort sichern.</summary>
        public void Stop()
        {
            _timer.Stop();
            Save();
            _timer.Stop();
        }

        private void Load()
        {
            try
            {
                var text = Store.Load(_id);
                Editor.Text = text;
                Editor.IsUndoEnabled = false; // Strg+Z soll nicht den geladenen Text entfernen
                Editor.IsUndoEnabled = true;
                Editor.IsReadOnly = false;
                _loaded = true;
                _dirty = false;
                _timer.Stop();
                ShowProblem(null);
            }
            catch (Exception ex)
            {
                // Nicht mit leerem Text weitermachen: der würde die vorhandene Notiz überschreiben
                Editor.IsReadOnly = true;
                ReportProblem("Die Notiz ist gerade nicht lesbar. Blockx versucht es gleich wieder.", ex);
            }
        }

        private void Save()
        {
            if (!_loaded || !_dirty)
                return;
            try
            {
                Store.Save(_id, Editor.Text);
                _dirty = false;
                ShowProblem(null);
            }
            catch (Exception ex)
            {
                ReportProblem("Noch nicht gespeichert. Blockx versucht es gleich wieder.", ex);
            }
        }

        private void ReportProblem(string text, Exception ex)
        {
            if (!_failed)
                Log.Error($"Notiz: {text} ({Store.PathOf(_id)})", ex);
            _failed = true;
            ShowProblem(text);
            _timer.Interval = RetryDelay;
            _timer.Start();
        }

        private void ShowProblem(string? text)
        {
            if (text == null)
                _failed = false;
            Problem.Text = text ?? "";
            Problem.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Editor_TextChanged(object sender, TextChangedEventArgs e)
        {
            Placeholder.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!_loaded)
                return;
            _dirty = true;
            _timer.Stop();
            _timer.Interval = SaveDelay;
            _timer.Start();
        }

        private void Editor_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => Save();
    }
}
