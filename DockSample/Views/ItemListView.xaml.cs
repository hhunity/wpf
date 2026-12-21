using System.Windows.Controls;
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
}
