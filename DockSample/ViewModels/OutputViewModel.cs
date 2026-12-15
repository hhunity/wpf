using System.Collections.ObjectModel;
using System.ComponentModel;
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
/// </summary>
public partial class OutputViewModel : PaneViewModel
{
    /// <summary>ためておく件数の上限（超えたら古いものから捨てる）</summary>
    private const int MaxCount = 5000;

    private readonly ObservableCollection<LogEntry> _entries = new();

    public OutputViewModel()
        : base("Tool_Output", "出力 - アプリケーションログ", DockLocation.Bottom, buttonText: "出力")
    {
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
    public void Add(LogEntry entry) =>
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _entries.Add(entry);
            if (_entries.Count > MaxCount) _entries.RemoveAt(0);
        });

    [RelayCommand]
    private void Clear() => _entries.Clear();
}
