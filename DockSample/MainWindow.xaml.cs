using System.Windows;
using System.Windows.Input;
using AvalonDock.Themes;
using DockSample.Docking;
using DockSample.Services;
using DockSample.Settings;
using DockSample.ViewModels;

namespace DockSample;

public partial class MainWindow : Window
{
    // コンストラクタインジェクション
    public MainWindow(MainViewModel viewModel, DockLayoutStore layoutStore,
                      ISettingsService settings, IDialogService dialogs, IAppearanceService appearance)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdateMaximizedMargin();

        // AvalonDock の色は DynamicResource では変わらないので、テーマが変わるたびにテーマごと入れ替える
        // （「標準」は null ＝ テーマを指定しない、AvalonDock のデフォルトの見た目）
        DockManager.Theme = CreateDockTheme(appearance.CurrentTheme);
        appearance.ThemeChanged += (_, _) => DockManager.Theme = CreateDockTheme(appearance.CurrentTheme);

        // レイアウトの復元・保存は DockingManager(View) が必要なので View 側で行う
        Loaded += (_, _) => layoutStore.Load(DockManager, viewModel.Panes);

        Closing += (_, e) =>
        {
            // 未保存の設定があれば確認する（「いいえ」なら保存せずに終了 → 次回は前回保存した値で起動）
            // 「はい」で保存先が未定なら保存先を聞く。そこでキャンセル・失敗したら終了を取りやめる
            if (settings.IsDirty)
            {
                var result = MessageBox.Show(this,
                    "設定に保存していない変更があります。保存しますか？",
                    "DockSample", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

                if (result == MessageBoxResult.Cancel) { e.Cancel = true; return; }
                if (result == MessageBoxResult.Yes && !settings.SaveInteractive(dialogs))
                {
                    e.Cancel = true;
                    return;
                }
            }

            layoutStore.Save(DockManager);
        };
    }

    /// <summary>
    /// アプリのテーマに近い AvalonDock の既存のテーマ（null ならテーマなし＝AvalonDock のデフォルト）。
    /// スレートに合う既存テーマはないので、いちばん近い VS2013 ダークを使う（タブ・ペインの見出しは灰色のダークになる）
    /// </summary>
    private static Theme? CreateDockTheme(AppTheme theme) => theme switch
    {
        AppTheme.Dark => new Vs2013DarkTheme(),
        AppTheme.Light => new Vs2013LightTheme(),
        AppTheme.Standard => null,
        _ => new Vs2013DarkTheme(),   // スレート
    };

    // ===== 自前のタイトルバー（MainWindow.xaml の WindowChrome） =====

    /// <summary>
    /// 左端のアイコン：クリックでシステムメニューをアイコンの真下に出す、ダブルクリックで閉じる（OS の標準の動きと同じ）
    /// </summary>
    private void AppIcon_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            SystemCommands.CloseWindow(this);
            return;
        }

        // PointToScreen は画面の実ピクセルを返すが、ShowSystemMenu は WPF の単位（1/96 インチ）で受け取るので変換する
        var screen = AppIcon.PointToScreen(new Point(0, AppIcon.ActualHeight));
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is { } target) screen = target.TransformFromDevice.Transform(screen);
        SystemCommands.ShowSystemMenu(this, screen);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    /// <summary>閉じる。Close() と同じなので、上の Closing（未保存の確認・レイアウト保存）も通る</summary>
    private void Close_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateMaximizedMargin();
    }

    /// <summary>
    /// OS の枠を消したウィンドウは、最大化すると見えない枠の分だけ画面の外にはみ出す
    /// （上のメニューや右上のボタンが少し欠ける）。その分だけ内側に寄せる。
    /// 縁の幅（WindowResizeBorderThickness）＋ 余白の枠（Windows 10/11 は 4px 程度）。
    /// まだ欠ける・すき間が空くときは PaddedBorder の値を調整する
    /// </summary>
    private void UpdateMaximizedMargin()
    {
        const double PaddedBorder = 4;
        if (WindowState == WindowState.Maximized)
        {
            var b = SystemParameters.WindowResizeBorderThickness;
            RootBorder.Margin = new Thickness(b.Left + PaddedBorder, b.Top + PaddedBorder,
                                              b.Right + PaddedBorder, b.Bottom + PaddedBorder);
            RootBorder.BorderThickness = new Thickness(0);
        }
        else
        {
            RootBorder.Margin = new Thickness(0);
            RootBorder.BorderThickness = new Thickness(1);
        }
    }
}
