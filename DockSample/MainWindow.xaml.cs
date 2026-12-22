using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AvalonDock.Themes;
using CommunityToolkit.Mvvm.Messaging;
using DockSample.Controls;
using DockSample.Docking;
using DockSample.Services;
using DockSample.Settings;
using DockSample.ViewModels;

namespace DockSample;

public partial class MainWindow : Window
{
    // コンストラクタインジェクション
    public MainWindow(MainViewModel viewModel, DockLayoutStore layoutStore,
                      ISettingsService settings, IDialogService dialogs, IAppearanceService appearance,
                      IMessenger messenger)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdateMaximizedMargin();

        // AvalonDock の色は DynamicResource では変わらないので、テーマが変わるたびにテーマごと入れ替える
        // （「標準」は null ＝ テーマを指定しない、AvalonDock のデフォルトの見た目）
        ApplyDockTheme(appearance.CurrentTheme);
        appearance.ThemeChanged += (_, _) => ApplyDockTheme(appearance.CurrentTheme);

        // エラー一覧から「この入力欄へ」と頼まれたら、フォーカスを移す（ViewModel は画面の部品を知らないので View で探す）
        messenger.Register<FocusFieldMessage>(this, (r, m) => ((MainWindow)r).FocusField(m));

        // レイアウトの復元・保存は DockingManager(View) が必要なので View 側で行う
        Loaded += (_, _) => layoutStore.Load(DockManager, viewModel.Panes);

        // 画面が出たら、別スレッドで見えないグラフを1回描いておく（グラフのタブを初めて開いたときに止まらないようにするため）。
        // 初回だけ遅いのは、描画に使う SkiaSharp のネイティブ DLL の読み込みと、ScottPlot の描画コードのコンパイル（JIT）のせい。
        // それを先に済ませておく。別スレッドなので起動中の画面は止まらない
        ContentRendered += (_, _) => Task.Run(WarmUpPlot);

        Closing += (_, e) =>
        {
            // 未保存の設定があれば確認する（「いいえ」なら保存せずに終了 → 次回は前回保存した値で起動）
            // 「はい」で保存先が未定なら保存先を聞く。そこでキャンセル・失敗したら終了を取りやめる
            if (settings.IsDirty)
            {
                var answer = dialogs.AskYesNoCancel("設定に保存していない変更があります。保存しますか？");

                if (answer is null) { e.Cancel = true; return; }
                if (answer == true && !settings.SaveInteractive(dialogs))
                {
                    e.Cancel = true;
                    return;
                }
            }

            layoutStore.Save(DockManager);
        };
    }

    /// <summary>
    /// エラーの入力欄へフォーカスを移す。
    /// 直前にペインを開いたりタブを切り替えたりしているので、画面が出来上がるのを待ってから探す。
    /// 隠れていたペインを開いた直後などでまだ見つからなければ、もう少し待ってもう一度だけ探す
    /// </summary>
    private void FocusField(FocusFieldMessage m)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (BoundFieldFocus.TryFocus(m.Owner, m.PropertyName)) return;
            Dispatcher.InvokeAsync(() => BoundFieldFocus.TryFocus(m.Owner, m.PropertyName),
                                   DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.ContextIdle);
    }

    /// <summary>
    /// AvalonDock のテーマを入れ、合わないところだけ色を上書きする。
    /// Vs2013DarkTheme では、フォーカス中のペインの選んでいるタブの見出しが黒になり、背景の上で読みにくい。
    /// 同じ名前の色を DockManager.Resources に直接置くと、テーマが入る辞書（MergedDictionaries）より優先される。
    /// ライトでは同じ場所が白い背景に青い文字なので、上書きはダーク系のときだけにする
    /// </summary>
    private void ApplyDockTheme(AppTheme theme)
    {
        DockManager.Theme = CreateDockTheme(theme);

        object[] activeTabText =
        [
            // Vs2013DarkTheme の見た目（テンプレート）は共通の AvalonDock.Themes.VS にあり、色もそちらの名前で引いている
            AvalonDock.Themes.VS.Themes.ResourceKeys.ToolWindowTabSelectedActiveText,
            AvalonDock.Themes.VS.Themes.ResourceKeys.DocumentWellTabSelectedActiveText,
        ];
        var isDark = DockManager.Theme is Vs2013DarkTheme;
        foreach (var key in activeTabText)
        {
            // 毎回入れ直すのは、テーマを切り替えると Brush.Text の中身（色）も差し替わるため
            if (isDark) DockManager.Resources[key] = FindResource("Brush.Text");
            else DockManager.Resources.Remove(key);
        }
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

    private static void WarmUpPlot()
    {
        try
        {
            var plot = new ScottPlot.Plot();
            plot.Add.Scatter(new double[] { 0, 1 }, new double[] { 0, 1 });
            plot.GetImageBytes(100, 100);
        }
        catch (Exception)
        {
            // 準備に失敗しても、グラフのタブを開いたときにいつもどおり準備されるだけなので、何もしない
        }
    }
}
