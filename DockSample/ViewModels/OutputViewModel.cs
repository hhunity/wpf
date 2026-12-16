using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DockSample.Services;
using NLog;

namespace DockSample.ViewModels;

/// <summary>
/// 「出力」ペイン：NLog のログを表に出す（ViewLogTarget から Add が呼ばれる）。
/// ・行は複数選んで Ctrl+C（右クリックの「コピー」）でコピーできる（タブ区切り）
/// ・レベル（これ以上を表示）と文字（メッセージ・ロガー名に含む）で絞り込める
/// ・ためておく件数の上限は nlog.config の View のターゲットの maxCount（超えたら古いものから捨てる）
/// ・「ファイルに保存」で、今表示しているログ（絞り込み後）をテキストファイルに書き出せる。「クリア」で全部消す
/// </summary>
public partial class OutputViewModel : PaneViewModel
{
    private const string TextFilter = "テキスト ファイル (*.log;*.txt)|*.log;*.txt|すべてのファイル (*.*)|*.*";

    private readonly ObservableCollection<LogEntry> _entries = new();
    private readonly IDialogService _dialogs;

    /// <summary>ためておく件数の上限（SetMaxCount で変える。超えたら古いものから捨てる）</summary>
    private int _maxCount = ViewLogTarget.DefaultMaxCount;

    public OutputViewModel(IDialogService dialogs)
        : base("Tool_Output", "出力 - アプリケーションログ", DockLocation.Bottom, buttonText: "出力")
    {
        _dialogs = dialogs;
        Entries = CollectionViewSource.GetDefaultView(_entries);
        Entries.Filter = Matches;
        MinLevel = LogLevel.Debug;
    }

    /// <summary>表に出す一覧（絞り込み済み）</summary>
    public ICollectionView Entries { get; }

    /// <summary>レベルの選択肢（Trace ～ Fatal）</summary>
    public IReadOnlyList<LogLevel> Levels { get; } = LogLevel.AllLoggingLevels.ToList();

    /// <summary>このレベル以上を表示する</summary>
    [ObservableProperty]
    public partial LogLevel? MinLevel { get; set; }

    /// <summary>メッセージかロガー名にこの文字を含むものだけ表示する（大文字小文字は区別しない。空なら全部）</summary>
    [ObservableProperty]
    public partial string? FilterText { get; set; }

    partial void OnMinLevelChanged(LogLevel? value) => Entries.Refresh();
    partial void OnFilterTextChanged(string? value) => Entries.Refresh();

    private bool Matches(object item)
    {
        if (item is not LogEntry e) return false;
        if (MinLevel is { } min && e.Level < min) return false;

        var text = FilterText?.Trim();
        return string.IsNullOrEmpty(text)
            || e.Message.Contains(text, StringComparison.OrdinalIgnoreCase)
            || e.Logger.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>1件足す。NLog からどのスレッドで呼ばれてもよい（表は UI スレッドで書き換える）</summary>
    public void Add(LogEntry entry) => OnUiThread(() =>
    {
        _entries.Add(entry);
        TrimToMax();
    });

    /// <summary>ためておく件数の上限を変える（減らしたら、超えた分を古いものから捨てる）。どのスレッドから呼んでもよい</summary>
    public void SetMaxCount(int maxCount) => OnUiThread(() =>
    {
        _maxCount = Math.Max(1, maxCount);
        TrimToMax();
    });

    private void TrimToMax()
    {
        while (_entries.Count > _maxCount) _entries.RemoveAt(0);
    }

    private static void OnUiThread(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);

    /// <summary>クリア：ためているログを全部消す（ファイルなど、ほかの出し先のログは消えない）</summary>
    [RelayCommand]
    private void Clear() => _entries.Clear();

    /// <summary>ファイルに保存：今表示しているログ（絞り込み後）を、テキストファイルに書き出す</summary>
    [RelayCommand]
    private void Export()
    {
        var lines = Entries.Cast<LogEntry>()
            .Select(e => $"{e.Time:yyyy-MM-dd HH:mm:ss.fff} [{e.Level.Name.ToUpperInvariant()}] {e.Logger}: {e.Message}")
            .ToList();
        if (lines.Count == 0)
        {
            _dialogs.ShowError("保存するログがありません。");
            return;
        }

        var path = _dialogs.ShowSaveFile("ログをファイルに保存", TextFilter, $"log_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        if (path is null) return;

        try
        {
            File.WriteAllLines(path, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex)
        {
            _dialogs.ShowError($"ログを保存できませんでした。\n{ex.Message}");
        }
    }
}
