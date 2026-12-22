using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace DockSample.Controls;

/// <summary>貼り付け・下へコピーで書き換えるセル1つ分</summary>
/// <param name="Item">行のデータ（表の行の ViewModel）</param>
/// <param name="Column">列の名前（列の SortMemberPath。DataGridTextColumn なら Binding のパスがそのまま入る）</param>
/// <param name="Text">入れる値（文字。数値や true/false への変換は受け取る側がする）</param>
public sealed record GridCellEdit(object Item, string Column, string Text);

/// <summary>
/// DataGrid の貼り付け・下へコピーを受け取る側（表の DataContext の ViewModel）が実装する。
/// 書き換えは ViewModel が持つ値の決まり（変換・Undo）に任せるため、View は文字を渡すだけにする
/// </summary>
public interface IGridCellEditor
{
    /// <summary>セルの値を文字で返す（下へコピーの元の値）</summary>
    string GetCellText(object item, string column);

    /// <summary>
    /// まとめて書き換える。全部で1回の操作（元に戻す1回分）にすること。
    /// 変換できない値・知らない列は飛ばしてよい
    /// </summary>
    void SetCellTexts(IReadOnlyList<GridCellEdit> edits);
}

/// <summary>
/// DataGrid に Excel と同じ貼り付け（Ctrl+V）と下へコピー（Ctrl+D）を付ける。
/// &lt;DataGrid controls:DataGridClipboard.IsEnabled="True" SelectionUnit="Cell" SelectionMode="Extended" ... /&gt;
///
/// ・Ctrl+V：1つの値なら、選んだ全部のセルに入れる。複数の値（タブ・改行区切り）なら、選んだ範囲の左上から同じ形で入れる。
///   コピーした行数より多くの行を選んでいれば、選んだ行それぞれに、コピーした行をくり返して入れる（1行コピー → 5行選んで貼る → 5行全部に入る）
/// ・Ctrl+D：選んだセルの列ごとに、一番上の値を下のセルに入れる
/// ・編集できない列（IsReadOnly）と、SortMemberPath のない列は飛ばす。表の行より下にはみ出した分は捨てる
/// ・コピー（Ctrl+C）は DataGrid に最初からある（テンプレート列は ClipboardContentBinding を付けるとコピーされる）
/// ・セルの入力中は、入力欄の貼り付けが先に動くので、ここは動かない
/// </summary>
public static class DataGridClipboard
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(DataGridClipboard),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private static readonly CommandBinding PasteBinding = new(ApplicationCommands.Paste, OnPaste, OnCanPaste);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid) return;
        if (e.NewValue is true)
        {
            grid.CommandBindings.Add(PasteBinding);
            grid.PreviewKeyDown += OnPreviewKeyDown;
        }
        else
        {
            grid.CommandBindings.Remove(PasteBinding);
            grid.PreviewKeyDown -= OnPreviewKeyDown;
        }
    }

    private static void OnCanPaste(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = sender is DataGrid { DataContext: IGridCellEditor } grid
                       && grid.SelectedCells.Count > 0
                       && Clipboard.ContainsText();
        e.Handled = true;
    }

    private static void OnPaste(object sender, ExecutedRoutedEventArgs e)
    {
        if (sender is not DataGrid { DataContext: IGridCellEditor editor } grid) return;
        e.Handled = true;

        var table = ParseTable(Clipboard.GetText());
        var cells = grid.SelectedCells
            .Select(c => (Row: grid.Items.IndexOf(c.Item), Col: c.Column.DisplayIndex))
            .Where(c => c.Row >= 0)
            .ToList();
        if (table.Count == 0 || cells.Count == 0) return;

        var edits = new List<GridCellEdit>();
        if (table is [[var single]])
        {
            // 値が1つなら、選んだ全部のセルに同じ値を入れる
            foreach (var (row, col) in cells)
                AddEdit(grid, edits, row, col, single);
        }
        else
        {
            var left = cells.Min(c => c.Col);
            var rows = cells.Select(c => c.Row).Distinct().Order().ToList();
            if (rows.Count > table.Count)
            {
                // コピーした行数より多くの行を選んでいる → 選んだ行それぞれに、コピーした行を上からくり返して入れる。
                // 行全体をコピーして、ほかの何行かにまとめて貼る使い方のため（飛び飛びに選んだ行にも入る）
                for (var k = 0; k < rows.Count; k++)
                {
                    var line = table[k % table.Count];
                    for (var c = 0; c < line.Length; c++)
                        AddEdit(grid, edits, rows[k], left + c, line[c]);
                }
            }
            else
            {
                // 選んだ範囲の左上から、コピーしたときと同じ形で入れる（選んだ行より下にはみ出してもよい）
                for (var r = 0; r < table.Count; r++)
                    for (var c = 0; c < table[r].Length; c++)
                        AddEdit(grid, edits, rows[0] + r, left + c, table[r][c]);
            }
        }

        if (edits.Count > 0) editor.SetCellTexts(edits);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.D || Keyboard.Modifiers != ModifierKeys.Control) return;
        if (sender is not DataGrid { DataContext: IGridCellEditor editor } grid) return;
        if (Keyboard.FocusedElement is TextBoxBase) return;   // 入力中のセルでは何もしない
        e.Handled = true;

        var edits = new List<GridCellEdit>();
        foreach (var group in grid.SelectedCells.GroupBy(c => c.Column))
        {
            if (!IsWritable(group.Key)) continue;
            var ordered = group.Where(c => grid.Items.IndexOf(c.Item) >= 0)
                               .OrderBy(c => grid.Items.IndexOf(c.Item))
                               .ToList();
            if (ordered.Count < 2) continue;

            var text = editor.GetCellText(ordered[0].Item, group.Key.SortMemberPath);
            edits.AddRange(ordered.Skip(1).Select(c => new GridCellEdit(c.Item, group.Key.SortMemberPath, text)));
        }

        if (edits.Count > 0) editor.SetCellTexts(edits);
    }

    private static void AddEdit(DataGrid grid, List<GridCellEdit> edits, int row, int displayIndex, string text)
    {
        if (row >= grid.Items.Count) return;
        var column = grid.Columns.FirstOrDefault(c => c.DisplayIndex == displayIndex);
        if (column is null || !IsWritable(column)) return;
        edits.Add(new GridCellEdit(grid.Items[row], column.SortMemberPath, text));
    }

    private static bool IsWritable(DataGridColumn column) =>
        !column.IsReadOnly && !string.IsNullOrEmpty(column.SortMemberPath);

    /// <summary>
    /// タブ区切り・改行区切りの文字を表にする（Excel や DataGrid のコピーと同じ形）。
    /// 最後の改行のあとの空行は捨てる（Excel はコピーの最後に改行を付けるため）
    /// </summary>
    private static List<string[]> ParseTable(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines.Select(line => line.Split('\t')).ToList();
    }
}
