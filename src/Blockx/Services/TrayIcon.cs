using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Blockx.Services
{
    /// <summary>Symbol im Infobereich der Taskleiste mit dem Blockx-Menü.</summary>
    public sealed class TrayIcon : IDisposable
    {
        private readonly App _app;
        private readonly NotifyIcon _notifyIcon;
        private readonly Icon _icon;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _privacyItem;
        private Action? _balloonAction;

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public TrayIcon(App app)
        {
            _app = app;
            _icon = LoadIcon();

            var menu = new ContextMenuStrip();
            var settingsItem = new ToolStripMenuItem("Einstellungen…", null, (_, _) => _app.OpenSettings());
            settingsItem.Font = new Font(settingsItem.Font, FontStyle.Bold);
            menu.Items.Add(settingsItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Neuer Block…", null, (_, _) => _app.CreateFenceInteractive()));
            menu.Items.Add(new ToolStripMenuItem("Neuer Ordner-Block…", null, (_, _) => _app.CreatePortalInteractive()));
            _toggleItem = new ToolStripMenuItem("Alle Blöcke ausblenden", null, (_, _) => _app.ToggleAll());
            menu.Items.Add(_toggleItem);
            _privacyItem = new ToolStripMenuItem("Privatmodus", null, (_, _) => _app.SetPrivacyMode(!_app.Settings.PrivacyMode));
            menu.Items.Add(_privacyItem);
            menu.Items.Add(new ToolStripMenuItem("Desktop-Symbole ordentlich anordnen", null, (_, _) => _app.ArrangeLooseIcons()));
            menu.Items.Add(new ToolStripMenuItem("Desktop jetzt nach Regeln einsortieren…", null, (_, _) => _app.SortDesktopByRules()));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Nach Updates suchen…", null, (_, _) => _app.OpenSettings(SettingsPage.Updates, checkForUpdates: true)));
            menu.Items.Add(new ToolStripMenuItem("Beenden", null, (_, _) => _app.ExitApp()));

            menu.Opening += (_, _) =>
            {
                _toggleItem.Text = _app.IsHidden ? "Alle Blöcke einblenden" : "Alle Blöcke ausblenden";
                _privacyItem.Checked = _app.Settings.PrivacyMode;
            };

            _notifyIcon = new NotifyIcon
            {
                Icon = _icon,
                Text = "Blockx",
                ContextMenuStrip = menu,
                Visible = true
            };
            _notifyIcon.BalloonTipClicked += (_, _) =>
            {
                var action = _balloonAction;
                _balloonAction = null;
                action?.Invoke();
            };
            _notifyIcon.BalloonTipClosed += (_, _) => _balloonAction = null;
            _notifyIcon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    _app.ToggleAll();
            };
        }

        /// <summary>Programmsymbol aus Assets\Blockx.ico – in passender Größe, damit es auch bei hoher Skalierung scharf ist.</summary>
        private static Icon LoadIcon()
        {
            try
            {
                var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Blockx.ico"));
                if (resource != null)
                {
                    using var stream = resource.Stream;
                    return new Icon(stream, SystemInformation.SmallIconSize);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Programmsymbol konnte nicht geladen werden", ex);
            }
            return CreateIcon();
        }

        /// <summary>Rückfallebene: zeichnet das Programmsymbol (vier abgerundete Blöcke) zur Laufzeit.</summary>
        private static Icon CreateIcon()
        {
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                var colors = new[]
                {
                    Color.FromArgb(0, 120, 212),
                    Color.FromArgb(0, 178, 148),
                    Color.FromArgb(255, 185, 0),
                    Color.FromArgb(232, 17, 35)
                };
                for (int i = 0; i < 4; i++)
                {
                    int x = 2 + (i % 2) * 15;
                    int y = 2 + (i / 2) * 15;
                    using var path = RoundedRect(new Rectangle(x, y, 13, 13), 4);
                    using var brush = new SolidBrush(colors[i]);
                    g.FillPath(brush, path);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            using var temp = Icon.FromHandle(hIcon);
            var icon = (Icon)temp.Clone();
            DestroyIcon(hIcon);
            return icon;
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Zeigt eine Windows-Benachrichtigung am Tray-Symbol.</summary>
        /// <param name="onClick">Wird ausgeführt, wenn die Benachrichtigung angeklickt wird.</param>
        public void ShowNotification(string title, string text, Action? onClick = null)
        {
            _balloonAction = onClick;
            _notifyIcon.ShowBalloonTip(8000, title, text, ToolTipIcon.Info);
        }

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _icon.Dispose();
        }
    }
}
