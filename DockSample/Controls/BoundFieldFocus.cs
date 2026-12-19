using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace DockSample.Controls;

/// <summary>
/// 「ある ViewModel のあるプロパティにバインドしている入力欄」を画面から探して、フォーカスを移す。
/// エラー一覧から、エラーの入力欄へ飛ぶのに使う。
///
/// ・XAML に目印を付けなくてよい。Text / Value / IsChecked / SelectedItem など、
///   どのプロパティのバインドでも「バインド先の ViewModel とプロパティ名」で見つける
/// ・開いている全ウィンドウ（フローティングのペインも別ウィンドウ）を探す
/// ・見えていない部品（閉じたタブの中・隠れた項目）は対象にしない
/// </summary>
public static class BoundFieldFocus
{
    /// <summary>見つかればフォーカスを移して true</summary>
    public static bool TryFocus(object owner, string propertyName)
    {
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible) continue;
            if (Find(window, owner, propertyName) is not { } element) continue;

            element.BringIntoView();   // スクロールの外にあれば見えるところまでスクロール

            // 自分でフォーカスを受けられない部品（NumericUpDown など UserControl）は、中の最初の入力欄へ
            if (!(element.Focusable && element.Focus()))
                FirstFocusable(element)?.Focus();

            if (Keyboard.FocusedElement is TextBox box && IsInside(box, element))
                box.SelectAll();   // すぐ打ち直せるように
            return true;
        }
        return false;
    }

    /// <summary>見た目の木を上から順に探す（最初に見つかったもの）</summary>
    private static FrameworkElement? Find(DependencyObject parent, object owner, string propertyName)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { IsVisible: false }) continue;   // 見えていない枝は丸ごと飛ばす

            if (child is FrameworkElement element && IsBoundTo(element, owner, propertyName))
                return element;

            if (Find(child, owner, propertyName) is { } found)
                return found;
        }
        return null;
    }

    /// <summary>この部品のどれかのプロパティが、owner.propertyName にバインドしているか</summary>
    private static bool IsBoundTo(FrameworkElement element, object owner, string propertyName)
    {
        // 表示だけの文字（TextBlock）や、ボタンのような押すだけのものは入力欄ではないので除く
        if (element is TextBlock or ButtonBase and not ToggleButton) return false;

        var values = element.GetLocalValueEnumerator();
        while (values.MoveNext())
        {
            if (BindingOperations.GetBindingExpression(element, values.Current.Property) is { } binding &&
                ReferenceEquals(binding.ResolvedSource, owner) &&
                binding.ResolvedSourcePropertyName == propertyName)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>中の部品で、最初にフォーカスを受けられるもの（NumericUpDown なら中の TextBox）</summary>
    private static UIElement? FirstFocusable(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { IsVisible: false }) continue;
            if (child is UIElement { Focusable: true, IsEnabled: true } element) return element;
            if (FirstFocusable(child) is { } found) return found;
        }
        return null;
    }

    private static bool IsInside(DependencyObject child, DependencyObject ancestor)
    {
        for (var d = child; d is not null; d = VisualTreeHelper.GetParent(d))
            if (ReferenceEquals(d, ancestor)) return true;
        return false;
    }
}
