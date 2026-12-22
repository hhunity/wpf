using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DockSample.ViewModels;
using System.Windows.Threading;

namespace DockSample.Views;

public partial class ItemListView : UserControl
{
    public ItemListView()
    {
        InitializeComponent();

        // 今のセルの行が変わったら（クリック・行の追加・元に戻す）、その行が見えるところまでスクロールする
        // （表示だけの処理なので View 側で行う）
        ItemsGrid.CurrentCellChanged += (_, _) =>
        {
            if (ItemsGrid.CurrentItem is not { } item) return;
            ItemsGrid.ScrollIntoView(item);

            // 行の追加などで ViewModel から行が選ばれたときは、セルが1つも選ばれていないので、名前のセルを選ぶ。
            // クリックのときはこのあとでクリックしたセルが選ばれるので、それを待ってから確かめる
            Dispatcher.InvokeAsync(() =>
            {
                if (ItemsGrid.CurrentItem != item || ItemsGrid.SelectedCells.Any(c => c.Item == item)) return;
                ItemsGrid.SelectedCells.Clear();
                ItemsGrid.SelectedCells.Add(new DataGridCellInfo(item, ItemsGrid.Columns[0]));
            }, DispatcherPriority.Background);
        };
    }

    /// <summary>
    /// 「Presets ▾」のメニューを、開くたびに作り直して出す。
    /// プリセットの一覧と固定の項目（保存・消す）を1つのメニューに並べるのは、XAML では CompositeCollection が要り、
    /// その中ではバインドの DataContext が届かず扱いづらいため、コードで並べている（コマンドは ViewModel のもの）
    /// </summary>
    private void PresetsButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ItemListViewModel vm || sender is not Button button) return;

        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };

        foreach (var preset in vm.FilterPresets)
        {
            menu.Items.Add(new MenuItem
            {
                Header = preset.Name,
                ToolTip = preset.Expression,
                Command = vm.ApplyPresetCommand,
                CommandParameter = preset,
            });
        }
        if (vm.FilterPresets.Count == 0)
            menu.Items.Add(new MenuItem { Header = "(No presets)", IsEnabled = false });

        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Save Current Filter...", Command = vm.SavePresetCommand });

        var delete = new MenuItem { Header = "Delete", IsEnabled = vm.FilterPresets.Count > 0 };
        foreach (var preset in vm.FilterPresets)
        {
            delete.Items.Add(new MenuItem
            {
                Header = preset.Name,
                ToolTip = preset.Expression,
                Command = vm.DeletePresetCommand,
                CommandParameter = preset,
            });
        }
        menu.Items.Add(delete);

        menu.IsOpen = true;
    }
}
