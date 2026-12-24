using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DockSample.Views;

/// <summary>
/// MessageBox と同じ使い方ができる、タイトルバーなしのダイアログ。
///   var result = MessageDialog.Show(owner, "保存しますか？", "DockSample", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
/// 戻り値も MessageBox と同じ MessageBoxResult。
/// </summary>
public partial class MessageDialog : Window
{
    // ボタンを押さずに閉じた（Esc / Alt+F4）ときの結果
    private MessageBoxResult _result;

    private MessageDialog(string message, string caption, MessageBoxButton buttons, MessageBoxImage icon)
    {
        InitializeComponent();

        Title = caption;   // タスクの切り替え（Alt+Tab）などで出る名前
        CaptionText.Text = caption;
        MessageText.Text = message;
        SetIcon(icon);

        _result = buttons switch
        {
            MessageBoxButton.OK => MessageBoxResult.OK,
            MessageBoxButton.YesNo => MessageBoxResult.No,
            _ => MessageBoxResult.Cancel,
        };

        var first = true;
        foreach (var (text, result) in ButtonsFor(buttons))
        {
            var button = new Button
            {
                Content = text,
                IsDefault = first,   // Enter で押される
                Margin = new Thickness(8, 0, 0, 0),
                Style = (Style)FindResource("Button.Default"),
            };
            button.Click += (_, _) =>
            {
                _result = result;
                Close();
            };
            ButtonPanel.Children.Add(button);
            first = false;
        }

        Loaded += (_, _) => (ButtonPanel.Children[0] as Button)?.Focus();

        // 表示したあとに、もう一度中身に合わせて大きさを決め直す。
        // 最初の大きさは、表示の拡大率（DPI）やフォントが決まりきる前に測られることがあり、
        // そのままだと本文の下の行が切れて、スクロールバーも出ないことがあるため
        ContentRendered += (_, _) =>
        {
            SizeToContent = SizeToContent.Manual;
            SizeToContent = SizeToContent.WidthAndHeight;
        };
    }

    /// <summary>ダイアログを出して、閉じるまで待つ。owner が表示中ならその真ん中に出す</summary>
    public static MessageBoxResult Show(Window? owner, string message, string caption,
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None)
    {
        var dialog = new MessageDialog(message, caption, buttons, icon);
        dialog.Open(owner, icon);
        return dialog._result;
    }

    /// <summary>
    /// 文字を1行入れてもらう（OK / キャンセル）。OK なら入れた文字、キャンセル・Esc なら null。
    /// 開いたときは initialText を全部選んだ状態にする（そのまま打てば置き換わる）
    /// </summary>
    public static string? ShowInput(Window? owner, string message, string caption, string initialText = "")
    {
        var dialog = new MessageDialog(message, caption, MessageBoxButton.OKCancel, MessageBoxImage.None);
        dialog.InputBox.Text = initialText;
        dialog.InputBox.Visibility = Visibility.Visible;

        // コンストラクタの Loaded（最初のボタンにフォーカス）より後に動くので、入力欄にフォーカスが来る
        dialog.Loaded += (_, _) =>
        {
            dialog.InputBox.Focus();
            dialog.InputBox.SelectAll();
        };

        dialog.Open(owner, MessageBoxImage.None);
        return dialog._result == MessageBoxResult.OK ? dialog.InputBox.Text : null;
    }

    private void Open(Window? owner, MessageBoxImage icon)
    {
        var dialog = this;
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        PlaySound(icon);
        dialog.ShowDialog();
    }

    private static IEnumerable<(string Text, MessageBoxResult Result)> ButtonsFor(MessageBoxButton buttons) => buttons switch
    {
        MessageBoxButton.OKCancel => [("OK", MessageBoxResult.OK), ("キャンセル", MessageBoxResult.Cancel)],
        MessageBoxButton.YesNo => [("はい", MessageBoxResult.Yes), ("いいえ", MessageBoxResult.No)],
        MessageBoxButton.YesNoCancel =>
            [("はい", MessageBoxResult.Yes), ("いいえ", MessageBoxResult.No), ("キャンセル", MessageBoxResult.Cancel)],
        _ => [("OK", MessageBoxResult.OK)],
    };

    private void SetIcon(MessageBoxImage icon)
    {
        // MessageBoxImage は同じ値に別名がある（Error = Hand = Stop、Warning = Exclamation、Information = Asterisk）
        var (glyph, brushKey) = icon switch
        {
            MessageBoxImage.Error => ("\uEA39", "Brush.Error"),
            MessageBoxImage.Warning => ("\uE7BA", "Brush.Warning"),
            MessageBoxImage.Question => ("\uE9CE", "Brush.Accent"),
            MessageBoxImage.Information => ("\uE946", "Brush.Accent"),
            _ => ("", ""),
        };

        if (glyph.Length == 0)
        {
            IconText.Visibility = Visibility.Collapsed;
            return;
        }

        IconText.Text = glyph;
        IconText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);   // テーマの色（DynamicResource と同じ）
    }

    private static void PlaySound(MessageBoxImage icon)
    {
        switch (icon)
        {
            case MessageBoxImage.Error: SystemSounds.Hand.Play(); break;
            case MessageBoxImage.Warning: SystemSounds.Exclamation.Play(); break;
            case MessageBoxImage.Question: SystemSounds.Question.Play(); break;
            case MessageBoxImage.Information: SystemSounds.Asterisk.Play(); break;
        }
    }

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // タイトルバーがないので、どこをつかんでも動かせるようにする（ボタンは自分でクリックを処理するので来ない）
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Key == Key.Escape)
        {
            Close();   // _result はボタンを押さずに閉じたときの値のまま
            e.Handled = true;
        }
        // 入力欄があるときの Ctrl+C は、入力欄の文字のコピーに任せる
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && InputBox.Visibility != Visibility.Visible)
        {
            try
            {
                Clipboard.SetText($"{CaptionText.Text}{Environment.NewLine}{Environment.NewLine}{MessageText.Text}");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // ほかのアプリがクリップボードを使っていて書けなかった。コピーできないだけなので無視
            }

            e.Handled = true;
        }
    }
}
