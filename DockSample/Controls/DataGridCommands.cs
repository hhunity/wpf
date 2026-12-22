using System.Windows.Controls;
using System.Windows.Input;

namespace DockSample.Controls;

/// <summary>
/// どの DataGrid でも使える、右クリックメニュー用のコマンド。
/// <code>
/// &lt;DataGrid.ContextMenu&gt;
///     &lt;ContextMenu&gt;
///         &lt;MenuItem Header="Reset Sort" Command="controls:DataGridCommands.ResetSort"
///                   CommandTarget="{Binding PlacementTarget, RelativeSource={RelativeSource AncestorType=ContextMenu}}" /&gt;
///     &lt;/ContextMenu&gt;
/// &lt;/DataGrid.ContextMenu&gt;
/// </code>
/// ・ResetSort：列の見出しのクリックで並べ替えたのを、元の順（ViewModel の Items の順）に戻す
///
/// CommandTarget を付けるのは、右クリックではフォーカスが表に移らないことがあり、
/// 付けないとコマンドが表まで届かず、メニューが押せないままになるため
/// </summary>
public static class DataGridCommands
{
    public static readonly RoutedUICommand ResetSort = new("Reset Sort", nameof(ResetSort), typeof(DataGridCommands));

    // XAML でコマンドを参照した時点で、全部の DataGrid にまとめて処理を登録する
    // （表ごとに CommandBindings を書かなくてよいようにするため）
    static DataGridCommands()
    {
        CommandManager.RegisterClassCommandBinding(typeof(DataGrid),
            new CommandBinding(ResetSort, OnResetSort, OnCanResetSort));
    }

    private static void OnCanResetSort(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = sender is DataGrid grid && grid.Items.SortDescriptions.Count > 0;
        e.Handled = true;
    }

    private static void OnResetSort(object sender, ExecutedRoutedEventArgs e)
    {
        if (sender is not DataGrid grid) return;
        grid.Items.SortDescriptions.Clear();

        // 見出しの ▲▼ は列ごとに持っているので、それも消す
        foreach (var column in grid.Columns)
            column.SortDirection = null;
        e.Handled = true;
    }
}
