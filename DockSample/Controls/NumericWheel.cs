using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DockSample.Controls;

/// <summary>
/// TextBox に付けると、フォーカスがあるときにマウスホイールで数値を増減できるようにする（添付プロパティ）。
/// ホイールで Increment ずつ（1刻み）、Shift か Ctrl を押しながらで LargeIncrement ずつ（未指定なら10刻み）。
///
/// 使い方（DataGrid の数値の列。セルを編集中の TextBox に付く）：
///   &lt;DataGridTextColumn.EditingElementStyle&gt;
///     &lt;Style TargetType="TextBox"&gt;
///       &lt;Setter Property="controls:NumericWheel.Increment" Value="0.1" /&gt;
///     &lt;/Style&gt;
///   &lt;/DataGridTextColumn.EditingElementStyle&gt;
///
/// ・Increment を付けた TextBox だけが対象（0 以下なら何もしない）
/// ・回すたびに値をすぐ反映する（バインド先に書き込む）。同じ項目の続けての変更なので、Undo は1回分にまとまる
/// ・Enter でも入力を確定する
/// </summary>
public static class NumericWheel
{
    /// <summary>ホイールの増減幅（これを付けると有効になる）</summary>
    public static readonly DependencyProperty IncrementProperty = DependencyProperty.RegisterAttached(
        "Increment", typeof(double), typeof(NumericWheel), new PropertyMetadata(0.0, OnIncrementChanged));

    public static double GetIncrement(DependencyObject d) => (double)d.GetValue(IncrementProperty);
    public static void SetIncrement(DependencyObject d, double value) => d.SetValue(IncrementProperty, value);

    /// <summary>Shift／Ctrl＋ホイールの増減幅。未指定（NaN）なら Increment の10倍</summary>
    public static readonly DependencyProperty LargeIncrementProperty = DependencyProperty.RegisterAttached(
        "LargeIncrement", typeof(double), typeof(NumericWheel), new PropertyMetadata(double.NaN));

    public static double GetLargeIncrement(DependencyObject d) => (double)d.GetValue(LargeIncrementProperty);
    public static void SetLargeIncrement(DependencyObject d, double value) => d.SetValue(LargeIncrementProperty, value);

    /// <summary>これより小さくしない（時間を 0 未満にしないなど）</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.RegisterAttached(
        "Minimum", typeof(double), typeof(NumericWheel), new PropertyMetadata(double.MinValue));

    public static double GetMinimum(DependencyObject d) => (double)d.GetValue(MinimumProperty);
    public static void SetMinimum(DependencyObject d, double value) => d.SetValue(MinimumProperty, value);

    /// <summary>これより大きくしない</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.RegisterAttached(
        "Maximum", typeof(double), typeof(NumericWheel), new PropertyMetadata(double.MaxValue));

    public static double GetMaximum(DependencyObject d) => (double)d.GetValue(MaximumProperty);
    public static void SetMaximum(DependencyObject d, double value) => d.SetValue(MaximumProperty, value);

    /// <summary>刻みの基準（Origin + n × Increment に丸める）。省略すると 0（0 から数えた倍数）</summary>
    public static readonly DependencyProperty OriginProperty = DependencyProperty.RegisterAttached(
        "Origin", typeof(double), typeof(NumericWheel), new PropertyMetadata(0.0));

    public static double GetOrigin(DependencyObject d) => (double)d.GetValue(OriginProperty);
    public static void SetOrigin(DependencyObject d, double value) => d.SetValue(OriginProperty, value);

    /// <summary>表示の小数の桁数（回したあとの文字。表の StringFormat=F2 とそろえる）</summary>
    public static readonly DependencyProperty DecimalPlacesProperty = DependencyProperty.RegisterAttached(
        "DecimalPlaces", typeof(int), typeof(NumericWheel), new PropertyMetadata(2));

    public static int GetDecimalPlaces(DependencyObject d) => (int)d.GetValue(DecimalPlacesProperty);
    public static void SetDecimalPlaces(DependencyObject d, int value) => d.SetValue(DecimalPlacesProperty, value);

    private static void OnIncrementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box) return;
        box.PreviewMouseWheel -= OnMouseWheel;
        box.PreviewKeyDown -= OnKeyDown;
        if ((double)e.NewValue > 0)
        {
            box.PreviewMouseWheel += OnMouseWheel;
            box.PreviewKeyDown += OnKeyDown;
        }
    }

    /// <summary>Enter で入力を確定する（フォーカスが外れるのを待たずにバインド先に書き込む）</summary>
    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    private static void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var box = (TextBox)sender;
        if (!box.IsKeyboardFocusWithin) return;   // フォーカスがないときは普通のスクロールに任せる
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)) return;

        e.Handled = true;   // 表がスクロールしないように（刻みに届かない小さい回転でも）

        // 高精細ホイールやタッチパッドは 1ノッチ(120)を細かく分けて何回も送ってくる。
        // 1イベント＝1刻みにすると進みすぎるので、120 たまるごとに1刻み進める
        var notches = WheelAccumulator.Take(box, e.Delta);
        if (notches == 0) return;

        var small = GetIncrement(box);
        var large = GetLargeIncrement(box);
        var fast = (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0;
        var step = !fast ? small : double.IsNaN(large) ? small * 10 : large;

        // 刻みに合わせて丸める（0.1 を足し続けたときの 0.30000000000000004 のような誤差を残さない）
        var next = value + notches * step;
        var origin = GetOrigin(box);
        next = Math.Round(origin + Math.Round((next - origin) / small) * small, 10);
        next = Math.Min(GetMaximum(box), Math.Max(GetMinimum(box), next));

        var digits = GetDecimalPlaces(box);
        box.Text = next.ToString("F" + digits, CultureInfo.CurrentCulture);
        box.SelectAll();
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();   // すぐ反映（グラフも描き直される）
    }
}

/// <summary>
/// ホイールの回転量（Delta）をコントロールごとにためて、1ノッチ（120）分たまるごとに「1回」として返す。
/// 普通のマウスは 1ノッチ＝Delta 120 が1回来るだけなので今までどおり。
/// 高精細ホイール・タッチパッドの細かい Delta（例えば 10 や 30）は合算されて、120 で1回になる。
/// 逆向きに回したら、ためていた分は捨てる（反転したのに前の向きに進む、を防ぐ）。
/// </summary>
internal static class WheelAccumulator
{
    private static readonly DependencyProperty RemainderProperty = DependencyProperty.RegisterAttached(
        "WheelRemainder", typeof(int), typeof(WheelAccumulator), new PropertyMetadata(0));

    /// <summary>delta を足して、進める回数（符号つき）を返す。余りは次に持ち越す</summary>
    public static int Take(DependencyObject owner, int delta)
    {
        var rest = (int)owner.GetValue(RemainderProperty);
        if (rest != 0 && Math.Sign(rest) != Math.Sign(delta)) rest = 0;   // 向きが変わったらリセット

        rest += delta;
        var notches = rest / Mouse.MouseWheelDeltaForOneLine;   // 120。0 方向に切り捨て
        owner.SetValue(RemainderProperty, rest - notches * Mouse.MouseWheelDeltaForOneLine);
        return notches;
    }
}
