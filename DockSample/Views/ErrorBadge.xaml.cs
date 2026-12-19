using System.Windows;
using System.Windows.Controls;
using DockSample.ViewModels;

namespace DockSample.Views;

public partial class ErrorBadge : UserControl
{
    public ErrorBadge() => InitializeComponent();

    /// <summary>印の種類（エラー：赤丸 / 警告：橙の三角）。省略時はエラー</summary>
    public IssueSeverity Severity
    {
        get => (IssueSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity), typeof(IssueSeverity), typeof(ErrorBadge),
        new PropertyMetadata(IssueSeverity.Error, OnSeverityChanged));

    private static void OnSeverityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var badge = (ErrorBadge)d;
        var warning = (IssueSeverity)e.NewValue == IssueSeverity.Warning;
        badge.ErrorShape.Visibility = warning ? Visibility.Collapsed : Visibility.Visible;
        badge.WarningShape.Visibility = warning ? Visibility.Visible : Visibility.Collapsed;
    }
}
