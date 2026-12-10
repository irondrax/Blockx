using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>Wer die Plätze der Elemente kennt und speichert (der Block).</summary>
    internal interface IFreeLayoutHost
    {
        /// <summary>Gespeicherter Platz eines Elements (null = noch keiner).</summary>
        (int Col, int Row)? StoredCell(object item);

        /// <summary>Elemente ohne gespeicherten Platz haben gerade einen bekommen.</summary>
        void CellsAssigned(IReadOnlyList<(object Item, (int Col, int Row) Cell)> assigned);
    }

    /// <summary>
    /// Anordnung „Symbole frei anordnen“: Jedes Element liegt in seiner Rasterzelle, Lücken bleiben frei.
    /// Zellen sind so breit wie das breiteste und mindestens so hoch wie <see cref="MinCellHeight"/>.
    /// </summary>
    public sealed class FreeGridPanel : Panel
    {
        public static readonly DependencyProperty MinCellHeightProperty = DependencyProperty.Register(
            nameof(MinCellHeight), typeof(double), typeof(FreeGridPanel),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double MinCellHeight
        {
            get => (double)GetValue(MinCellHeightProperty);
            set => SetValue(MinCellHeightProperty, value);
        }

        /// <summary>Größe einer Zelle (nach dem letzten Messen).</summary>
        public Size CellSize { get; private set; }

        /// <summary>Spalten bei der aktuellen Breite.</summary>
        public int Columns { get; private set; } = 1;

        private readonly Dictionary<object, (int Col, int Row)> _shown = new();

        /// <summary>Wo ein Element gerade angezeigt wird.</summary>
        public (int Col, int Row)? ShownCell(object item) => _shown.TryGetValue(item, out var cell) ? cell : null;

        /// <summary>Alle angezeigten Plätze.</summary>
        public IReadOnlyDictionary<object, (int Col, int Row)> Shown => _shown;

        /// <summary>Zelle unter einem Punkt der Fläche (kann rechts außerhalb liegen; links/oben auf 0 begrenzt).</summary>
        public (int Col, int Row) CellAt(Point point)
        {
            if (CellSize.Width <= 0 || CellSize.Height <= 0)
                return (0, 0);
            return (Math.Clamp((int)Math.Floor(point.X / CellSize.Width), 0, Columns - 1),
                    Math.Max(0, (int)Math.Floor(point.Y / CellSize.Height)));
        }

        /// <summary>Zelle, deren Mitte einem Punkt am nächsten liegt (für die linke obere Ecke eines gezogenen Symbols).</summary>
        public (int Col, int Row) NearestCell(Point topLeft) =>
            CellAt(new Point(topLeft.X + CellSize.Width / 2, topLeft.Y + CellSize.Height / 2));

        public Point CellOrigin((int Col, int Row) cell) => new(cell.Col * CellSize.Width, cell.Row * CellSize.Height);

        private IFreeLayoutHost? Host => Window.GetWindow(this) as IFreeLayoutHost;

        protected override Size MeasureOverride(Size availableSize)
        {
            double cellWidth = 0, cellHeight = MinCellHeight;
            foreach (UIElement child in InternalChildren)
            {
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                cellWidth = Math.Max(cellWidth, child.DesiredSize.Width);
                cellHeight = Math.Max(cellHeight, child.DesiredSize.Height);
            }
            if (cellWidth <= 0)
                cellWidth = 1;
            if (cellHeight <= 0)
                cellHeight = 1;
            CellSize = new Size(cellWidth, cellHeight);
            Columns = double.IsInfinity(availableSize.Width)
                ? Math.Max(1, (int)Math.Ceiling(Math.Sqrt(InternalChildren.Count)))
                : Math.Max(1, (int)Math.Floor((availableSize.Width + 0.5) / cellWidth));

            Layout();
            int rows = _shown.Count == 0 ? 0 : _shown.Values.Max(c => c.Row) + 1;
            double width = double.IsInfinity(availableSize.Width) ? Columns * cellWidth : availableSize.Width;
            return new Size(width, rows * cellHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (UIElement child in InternalChildren)
            {
                var item = ItemOf(child);
                var cell = item != null && _shown.TryGetValue(item, out var c) ? c : (0, 0);
                // volle Zellbreite, aber nur so hoch wie das Element (sonst wäre die Markierung zu groß)
                child.Arrange(new Rect(CellOrigin(cell), new Size(CellSize.Width, child.DesiredSize.Height)));
            }
            return finalSize;
        }

        private static object? ItemOf(UIElement child) => (child as FrameworkElement)?.DataContext;

        /// <summary>Plätze aller Elemente bestimmen; Elemente ohne gespeicherten Platz meldet es dem Block.</summary>
        private void Layout()
        {
            var host = Host;
            var items = InternalChildren.Cast<UIElement>().Select(ItemOf).ToList();
            var wanted = items.Select(i => i == null ? null : host?.StoredCell(i)).ToList();
            var cells = FreeLayout.Arrange(wanted, Columns);

            _shown.Clear();
            var assigned = new List<(object Item, (int Col, int Row) Cell)>();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is not { } item)
                    continue;
                _shown[item] = cells[i];
                if (wanted[i] == null)
                    assigned.Add((item, cells[i]));
            }
            if (assigned.Count > 0)
                host?.CellsAssigned(assigned);
        }
    }
}
