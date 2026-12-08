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
        private readonly ToolStripMenuItem _doubleClickItem;
        private readonly ToolStripMenuItem _hideIconsItem;
        private readonly ToolStripMenuItem _autostartItem;

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public TrayIcon(App app)
        {
            _app = app;
            _icon = CreateIcon();

            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("Neuer Block…", null, (_, _) => _app.CreateFenceInteractive()));
            _toggleItem = new ToolStripMenuItem("Alle Blöcke ausblenden", null, (_, _) => _app.ToggleAll());
            menu.Items.Add(_toggleItem);
            menu.Items.Add(new ToolStripMenuItem("Blockx-Ordner öffnen", null, (_, _) => _app.OpenFencesRoot()));
            menu.Items.Add(new ToolStripSeparator());

            _doubleClickItem = new ToolStripMenuItem("Doppelklick auf Desktop blendet aus/ein", null, (_, _) =>
            {
                _app.Settings.HideOnDesktopDoubleClick = !_app.Settings.HideOnDesktopDoubleClick;
                _app.SaveSettings();
            });
            _hideIconsItem = new ToolStripMenuItem("Desktop-Symbole mit ausblenden", null, (_, _) =>
            {
                _app.Settings.HideDesktopIconsToo = !_app.Settings.HideDesktopIconsToo;
                _app.SaveSettings();
            });
            _autostartItem = new ToolStripMenuItem("Mit Windows starten", null, (_, _) => Autostart.SetEnabled(!Autostart.IsEnabled));
            menu.Items.Add(_doubleClickItem);
            menu.Items.Add(_hideIconsItem);
            menu.Items.Add(_autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Beenden", null, (_, _) => _app.ExitApp()));

            menu.Opening += (_, _) =>
            {
                _toggleItem.Text = _app.IsHidden ? "Alle Blöcke einblenden" : "Alle Blöcke ausblenden";
                _doubleClickItem.Checked = _app.Settings.HideOnDesktopDoubleClick;
                _hideIconsItem.Checked = _app.Settings.HideDesktopIconsToo;
                _autostartItem.Checked = Autostart.IsEnabled;
            };

            _notifyIcon = new NotifyIcon
            {
                Icon = _icon,
                Text = "Blockx",
                ContextMenuStrip = menu,
                Visible = true
            };
            _notifyIcon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    _app.ToggleAll();
            };
        }

        /// <summary>Zeichnet das Programmsymbol (vier abgerundete Blöcke) zur Laufzeit.</summary>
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

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _icon.Dispose();
        }
    }
}
