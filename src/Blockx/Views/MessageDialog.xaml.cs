using System.Media;
using System.Windows;
using System.Windows.Controls;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>Meldung bzw. Rückfrage im Blockx-Stil (hell/dunkel wie Windows). Aufruf über <see cref="Dialogs"/>.</summary>
    public partial class MessageDialog : Window
    {
        private MessageBoxResult _result;

        internal MessageDialog(string text, string caption, MessageBoxButton buttons, MessageBoxImage image,
            MessageBoxResult defaultResult, string? yesText, string? noText)
        {
            InitializeComponent();
            SystemTheme.Track(this);
            Title = caption;

            var (heading, body) = DialogText.Split(text);
            HeadingText.Text = heading ?? "";
            HeadingText.Visibility = heading == null ? Visibility.Collapsed : Visibility.Visible;
            BodyText.Text = body;
            BodyText.Visibility = body.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (body.Length == 0)
                HeadingText.Margin = new Thickness(0);

            (string glyph, string brush) = image switch
            {
                MessageBoxImage.Warning => ("", "WarningBrush"),
                MessageBoxImage.Error => ("", "ErrorBrush"),
                MessageBoxImage.Question => ("", "AccentBrush"),
                MessageBoxImage.Information => ("", "AccentBrush"),
                _ => ("", "AccentBrush")
            };
            IconText.Text = glyph;
            IconText.Visibility = glyph.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            IconText.SetResourceReference(TextBlock.ForegroundProperty, brush);

            _result = (MessageBoxResult)DialogText.CancelResult((int)buttons);
            foreach (var (label, value, isDefault, isCancel) in
                     DialogText.Buttons((int)buttons, (int)defaultResult, yesText, noText))
            {
                var button = new Button
                {
                    Content = label,
                    MinWidth = 110,
                    Margin = new Thickness(ButtonRow.Children.Count == 0 ? 0 : 8, 0, 0, 0),
                    IsDefault = isDefault,
                    IsCancel = isCancel
                };
                if (isDefault)
                    button.SetResourceReference(StyleProperty, "AccentButton");
                var result = (MessageBoxResult)value;
                button.Click += (_, _) =>
                {
                    _result = result;
                    Close();
                };
                ButtonRow.Children.Add(button);
                if (isDefault)
                    Loaded += (_, _) => button.Focus();
            }

            Loaded += (_, _) =>
            {
                Activate();
                switch (image)
                {
                    case MessageBoxImage.Warning: SystemSounds.Exclamation.Play(); break;
                    case MessageBoxImage.Error: SystemSounds.Hand.Play(); break;
                    case MessageBoxImage.Question: SystemSounds.Question.Play(); break;
                    case MessageBoxImage.Information: SystemSounds.Asterisk.Play(); break;
                }
            };
        }

        internal MessageBoxResult ShowAndWait()
        {
            ShowDialog();
            return _result;
        }
    }
}
