using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DockSample.ViewModels;

namespace DockSample.Views;

public partial class ErrorListView : UserControl
{
    public ErrorListView() => InitializeComponent();

    /// <summary>行をダブルクリック：その場所を開く（見出しや空いているところのダブルクリックは無視）</summary>
    private void ErrorGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(ErrorGrid, source) is DataGridRow row)
        {
            Open(row.Item);
        }
    }

    /// <summary>Enter：選んでいる行の場所を開く（DataGrid の「次の行へ移動」はさせない）</summary>
    private void ErrorGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ErrorGrid.SelectedItem is { } item)
        {
            Open(item);
            e.Handled = true;
        }
    }

    private void Open(object item)
    {
        if (DataContext is ErrorListViewModel vm && item is ErrorItem error)
            vm.GoToErrorCommand.Execute(error);
    }
}
