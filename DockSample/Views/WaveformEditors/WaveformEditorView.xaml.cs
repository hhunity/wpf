using System.Globalization;
using System.Windows.Controls;
using System.Windows.Input;
using DockSample.ViewModels;

namespace DockSample.Views.WaveformEditors;

/// <summary>パルスを持つ機種の編集欄（初期電圧・パルスの一覧・セグメントの表）</summary>
public partial class WaveformEditorView : UserControl
{
    public WaveformEditorView() => InitializeComponent();

    /// <summary>
    /// セグメントの表でセルを移った：その行を選んだことにする（グラフで目立たせる）。
    /// クリックしたセルによっては行の選択（SelectedItem）が変わらないことがあるので、今いるセルの行からも拾う
    /// </summary>
    private void SegmentGrid_CurrentCellChanged(object? sender, EventArgs e)
    {
        if (sender is DataGrid { DataContext: WaveformEditorViewModel editor } grid &&
            grid.CurrentItem is SegmentRowViewModel row && editor.SelectedSegment != row)
            editor.SelectedSegment = row;
    }

    /// <summary>
    /// スルーレートのセルを編集中にホイール：到達時間を1刻み変えたスルーレートにする（上で速く、下で遅く）。
    /// スルーレートには刻みがない（電圧の差 ÷ 到達時間で決まる）ので、NumericWheel ではなくここで扱う
    /// </summary>
    private void SlewRateEditor_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not TextBox { IsKeyboardFocusWithin: true } box || box.DataContext is not SegmentRowViewModel row) return;

        row.StepSlewRate(Math.Sign(e.Delta));
        box.Text = row.SlewRate.ToString("0.####", CultureInfo.CurrentCulture);
        box.SelectAll();
        e.Handled = true;   // 表がスクロールしないように
    }
}
