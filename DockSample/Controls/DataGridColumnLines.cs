using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace DockSample.Controls;

/// <summary>
/// DataGrid に付けると、行が少なくて下が空いているところにも、列の区切りの縦線を引く（添付プロパティ）。
/// DataGrid の縦線は「行（セル）の右端の線」なので、行がないところには出ない。その空いたところに、
/// 見出しの右端の位置で同じ色（VerticalGridLinesBrush）の線を足す。
///
/// 使い方：
///   &lt;DataGrid GridLinesVisibility="Vertical" controls:DataGridColumnLines.FillEmptyArea="True" ... /&gt;
///
/// ・GridLinesVisibility が Vertical か All のときだけ引く
/// ・線は Adorner（DataGrid の上に重ねる絵）に描くので、クリックやスクロールの邪魔はしない
/// ・列幅の変更・列の並べ替え・横スクロール・行の追加・テーマの切り替えに合わせて引き直す
/// </summary>
public static class DataGridColumnLines
{
    public static readonly DependencyProperty FillEmptyAreaProperty =
        DependencyProperty.RegisterAttached(
            "FillEmptyArea", typeof(bool), typeof(DataGridColumnLines),
            new PropertyMetadata(false, OnFillEmptyAreaChanged));

    public static bool GetFillEmptyArea(DependencyObject obj) => (bool)obj.GetValue(FillEmptyAreaProperty);

    public static void SetFillEmptyArea(DependencyObject obj, bool value) => obj.SetValue(FillEmptyAreaProperty, value);

    // DataGrid ごとの Adorner（付いている間だけ持つ）
    private static readonly DependencyProperty AdornerProperty =
        DependencyProperty.RegisterAttached(
            "Adorner", typeof(EmptyAreaLinesAdorner), typeof(DataGridColumnLines));

    private static void OnFillEmptyAreaChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            grid.Loaded += Grid_Loaded;
            grid.Unloaded += Grid_Unloaded;
            if (grid.IsLoaded)
            {
                Attach(grid);
            }
        }
        else
        {
            grid.Loaded -= Grid_Loaded;
            grid.Unloaded -= Grid_Unloaded;
            Detach(grid);
        }
    }

    private static void Grid_Loaded(object sender, RoutedEventArgs e) => Attach((DataGrid)sender);

    private static void Grid_Unloaded(object sender, RoutedEventArgs e) => Detach((DataGrid)sender);

    private static void Attach(DataGrid grid)
    {
        if (grid.GetValue(AdornerProperty) is EmptyAreaLinesAdorner)
        {
            return;
        }

        // AvalonDock でペインを動かすと付け直しになる（Unloaded → Loaded）
        var layer = AdornerLayer.GetAdornerLayer(grid);
        if (layer is null)
        {
            return;
        }

        var adorner = new EmptyAreaLinesAdorner(grid);
        layer.Add(adorner);
        grid.SetValue(AdornerProperty, adorner);
    }

    private static void Detach(DataGrid grid)
    {
        if (grid.GetValue(AdornerProperty) is not EmptyAreaLinesAdorner adorner)
        {
            return;
        }

        adorner.Stop();
        AdornerLayer.GetAdornerLayer(grid)?.Remove(adorner);
        grid.ClearValue(AdornerProperty);
    }

    /// <summary>空いたところに縦線を描く Adorner。</summary>
    private sealed class EmptyAreaLinesAdorner : Adorner
    {
        private static readonly DependencyPropertyDescriptor BrushDescriptor =
            DependencyPropertyDescriptor.FromProperty(DataGrid.VerticalGridLinesBrushProperty, typeof(DataGrid));

        private static readonly DependencyPropertyDescriptor LinesDescriptor =
            DependencyPropertyDescriptor.FromProperty(DataGrid.GridLinesVisibilityProperty, typeof(DataGrid));

        private readonly DataGrid _grid;

        // 前回描いた内容。変わったときだけ描き直す（LayoutUpdated は何度も来るので）
        private Rect _area = Rect.Empty;
        private double[] _xs = [];
        private Brush? _brush;

        public EmptyAreaLinesAdorner(DataGrid grid) : base(grid)
        {
            _grid = grid;
            IsHitTestVisible = false;
            _grid.LayoutUpdated += Grid_LayoutUpdated;
            _grid.IsVisibleChanged += Grid_IsVisibleChanged;
            BrushDescriptor.AddValueChanged(_grid, Grid_LinesChanged);
            LinesDescriptor.AddValueChanged(_grid, Grid_LinesChanged);
        }

        public void Stop()
        {
            _grid.LayoutUpdated -= Grid_LayoutUpdated;
            _grid.IsVisibleChanged -= Grid_IsVisibleChanged;
            BrushDescriptor.RemoveValueChanged(_grid, Grid_LinesChanged);
            LinesDescriptor.RemoveValueChanged(_grid, Grid_LinesChanged);
        }

        private void Grid_LayoutUpdated(object? sender, EventArgs e) => Update(force: false);

        private void Grid_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => Update(force: true);

        private void Grid_LinesChanged(object? sender, EventArgs e) => Update(force: true);

        private void Update(bool force)
        {
            var (area, xs) = Compute();
            var brush = _grid.VerticalGridLinesBrush;
            if (!force && area == _area && brush == _brush && xs.SequenceEqual(_xs))
            {
                return;
            }

            _area = area;
            _xs = xs;
            _brush = brush;
            InvalidateVisual();
        }

        /// <summary>線を引く範囲（DataGrid 上の座標）と、線の x 位置を求める。引かないときは Rect.Empty。</summary>
        private (Rect Area, double[] Xs) Compute()
        {
            var lines = _grid.GridLinesVisibility;
            if (!_grid.IsVisible || (lines != DataGridGridLinesVisibility.Vertical && lines != DataGridGridLinesVisibility.All))
            {
                return (Rect.Empty, []);
            }

            // 行が並ぶところ（見出しの下・スクロールバーの内側）
            var presenter = FindDescendant<ScrollContentPresenter>(_grid);
            if (presenter is null || presenter.ActualHeight <= 0)
            {
                return (Rect.Empty, []);
            }

            var body = presenter.TransformToAncestor(_grid)
                .TransformBounds(new Rect(0, 0, presenter.ActualWidth, presenter.ActualHeight));

            // 最後の行の下から。最後の行が作られていない＝行で埋まっているので、引かない
            var top = body.Top;
            var count = _grid.Items.Count;
            if (count > 0)
            {
                if (_grid.ItemContainerGenerator.ContainerFromIndex(count - 1) is not DataGridRow row || !row.IsVisible)
                {
                    return (Rect.Empty, []);
                }

                top = row.TransformToAncestor(_grid).Transform(new Point(0, row.ActualHeight)).Y;
            }

            if (top >= body.Bottom)
            {
                return (Rect.Empty, []);
            }

            var area = new Rect(body.Left, top, body.Width, body.Bottom - top);

            // 見出しの右端 = 列の区切り。横スクロール・並べ替えもこれで追える
            var xs = new List<double>();
            foreach (var header in FindDescendants<DataGridColumnHeader>(_grid))
            {
                if (header.Column is null || !header.IsVisible)
                {
                    continue; // 右の余白を埋める見出し（Column なし）は飛ばす
                }

                var right = header.TransformToAncestor(_grid).Transform(new Point(header.ActualWidth, 0)).X;
                var x = Math.Round(right) - 0.5; // セルの線（右端の 1px）と同じ位置。にじまないよう 0.5 ずらす
                if (x > area.Left && x < area.Right)
                {
                    xs.Add(x);
                }
            }

            xs.Sort();
            return (area, xs.ToArray());
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (_area.IsEmpty || _xs.Length == 0 || _brush is null)
            {
                return;
            }

            var pen = new Pen(_brush, 1);
            pen.Freeze();
            foreach (var x in _xs)
            {
                drawingContext.DrawLine(pen, new Point(x, _area.Top), new Point(x, _area.Bottom));
            }
        }

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            // 浅いところから探す（セル編集中の TextBox の中にも ScrollContentPresenter があるため）
            var queue = new Queue<DependencyObject>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                var n = VisualTreeHelper.GetChildrenCount(current);
                for (var i = 0; i < n; i++)
                {
                    var child = VisualTreeHelper.GetChild(current, i);
                    if (child is T found)
                    {
                        return found;
                    }

                    queue.Enqueue(child);
                }
            }

            return null;
        }

        private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
        {
            var n = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T found)
                {
                    yield return found;
                    continue; // 見出しの中に見出しはない
                }

                // 行の中までは探さない（見出しは DataGridColumnHeadersPresenter の中だけ）
                if (child is DataGridRowsPresenter)
                {
                    continue;
                }

                foreach (var inner in FindDescendants<T>(child))
                {
                    yield return inner;
                }
            }
        }
    }
}
