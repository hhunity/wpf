using System.Collections.Specialized;
using System.Windows.Controls;

namespace DockSample.Views;

public partial class OutputView : UserControl
{
    public OutputView()
    {
        InitializeComponent();

        // ログが増えたら一番下までスクロールする（行を選んでいる＝読んでいる・コピーしようとしているときは動かさない）
        ((INotifyCollectionChanged)LogGrid.Items).CollectionChanged += (_, e) =>
        {
            if (e.Action != NotifyCollectionChangedAction.Add) return;
            if (LogGrid.SelectedItems.Count > 0 || LogGrid.Items.Count == 0) return;
            LogGrid.ScrollIntoView(LogGrid.Items[^1]);
        };
    }
}
