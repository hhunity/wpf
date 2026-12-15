using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using DockSample.Docking;
using DockSample.Graphs;
using DockSample.Services;
using DockSample.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using NLog.Config;

namespace DockSample;

public partial class App : Application
{
    private ServiceProvider? _provider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();

        // Services
        services.AddSingleton<ILogService, LogService>();
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<DockLayoutStore>();
        services.AddSingleton<IAppearanceService, AppearanceService>();
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<IDialogService, DialogService>();

        // グラフ：機種のデータ → 線 の変換（機種を増やしたら1行足す）
        services.AddSingleton<ISeriesConverter, WaveformSeriesConverter>();
        services.AddSingleton<ISeriesConverter, DcSourceSeriesConverter>();

        // ドッキングペイン。PaneViewModel として登録した順にトグルボタンが並ぶ。
        // ペインを増やすときはここに1行足して、App.xaml に DataTemplate を足すだけ。
        // 第2引数 = タブ/フローティングのタイトル、buttonText = 上部ボタンの表示（省略時はタイトルと同じ）
        services.AddSingleton<PaneViewModel>(_ => new DocumentViewModel("Document_1", "メモ.txt", buttonText: "メモ"));
        services.AddSingleton<PaneViewModel>(_ => new DocumentViewModel("Document_2", "ドキュメント2"));
        services.AddSingleton<PaneViewModel, ItemListViewModel>();
        services.AddSingleton<PaneViewModel, GraphViewModel>();
        services.AddSingleton<PaneViewModel, ExplorerViewModel>();
        services.AddSingleton<PaneViewModel, PropertiesViewModel>();
        services.AddSingleton<OutputViewModel>();   // ログの出し先として起動時に使うので、具体的な型でも取り出せるようにする
        services.AddSingleton<PaneViewModel>(sp => sp.GetRequiredService<OutputViewModel>());   // ペインとしては同じインスタンス
        services.AddSingleton<PaneViewModel, SettingsViewModel>();

        // 設定ペインの左タブのページ（登録順にタブが並ぶ）
        services.AddSingleton<SettingsPageViewModel, GeneralPageViewModel>();
        services.AddSingleton<SettingsPageViewModel, AppearancePageViewModel>();

        // Main
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        _provider = services.BuildServiceProvider();

        // ログの設定は、ほかのサービス（設定の読み込みなど）がログを書くより前に済ませる
        ConfigureLogging(_provider.GetRequiredService<OutputViewModel>());

        _provider.GetRequiredService<MainWindow>().Show();

        // 起動時の設定の読み込みで問題があれば知らせる（読めずに初期値で起動した、.bak を使った など）
        if (_provider.GetRequiredService<ISettingsService>().LoadProblem is { } problem)
            _provider.GetRequiredService<IDialogService>().ShowWarning(problem);
    }

    /// <summary>
    /// NLog の設定に「出力ペインへ出す」ターゲットを足す。
    /// nlog.config（ファイルへの出力など）があればそれに足し、なければこれだけの設定になる
    /// </summary>
    private static void ConfigureLogging(OutputViewModel output)
    {
        var config = LogManager.Configuration ?? new LoggingConfiguration();
        config.AddRule(LogLevel.Trace, LogLevel.Fatal, new ViewLogTarget(output.Add));
        LogManager.Configuration = config;   // 入れ直すと反映される
    }

    protected override void OnExit(ExitEventArgs e)
    {
        LogManager.Shutdown();   // 書きかけのログを書き出してから終わる
        _provider?.Dispose();
        base.OnExit(e);
    }
}
