using System.Windows;
using Blockx.Services;

namespace Blockx.Views
{
    public partial class InputDialog : Window
    {
        private InputDialog(string title, string prompt, string initial, int selectLength)
        {
            InitializeComponent();
            SystemTheme.Track(this);
            Title = $"Blockx – {title}";
            HeadingText.Text = title;
            PromptText.Text = prompt;
            InputBox.Text = initial;
            Loaded += (_, _) =>
            {
                Activate();
                InputBox.Focus();
                InputBox.Select(0, selectLength < 0 ? initial.Length : selectLength);
            };
        }

        /// <summary>Fragt einen Text ab. Gibt null zurück, wenn abgebrochen wurde.</summary>
        /// <param name="selectLength">Wie viele Zeichen vorausgewählt werden (-1 = alles).</param>
        public static string? Ask(string title, string prompt, string initial = "", int selectLength = -1)
        {
            var dialog = new InputDialog(title, prompt, initial, selectLength);
            if (dialog.ShowDialog() != true)
                return null;
            var text = dialog.InputBox.Text.Trim();
            return text.Length == 0 ? null : text;
        }

        private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
