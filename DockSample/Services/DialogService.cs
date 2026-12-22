using System.IO;
using System.Windows;
using DockSample.Views;
using Microsoft.Win32;

namespace DockSample.Services;

/// <summary>
/// フォルダ選択やメッセージのダイアログ。
/// ViewModel から直接 OpenFolderDialog / MessageBox を使わず、このサービス経由で出す（MVVM のため）。
/// ・メッセージは自作の MessageDialog（タイトルバーなし・テーマの色）で出す
/// ・ファイル・フォルダの選択は Windows のダイアログのまま（見た目は変えられない）
/// </summary>
public interface IDialogService
{
    /// <summary>フォルダを選ぶダイアログ（中で「新しいフォルダー」も作れる）。キャンセルなら null</summary>
    string? ShowSelectFolder(string title, string? initialFolder = null);

    /// <summary>開くファイルを選ぶダイアログ。filter は "JSON ファイル|*.json" の形。キャンセルなら null</summary>
    string? ShowOpenFile(string title, string filter);

    /// <summary>保存先のファイルを選ぶダイアログ（上書きは確認される）。キャンセルなら null</summary>
    string? ShowSaveFile(string title, string filter, string defaultFileName);

    /// <summary>確認（OK / キャンセル）。OK なら true</summary>
    bool Confirm(string message);

    /// <summary>はい / いいえ / キャンセル の質問。はい = true、いいえ = false、キャンセル（Esc）= null</summary>
    bool? AskYesNoCancel(string message);

    /// <summary>お知らせの表示（OK だけ。「保存しました」など、普通の知らせ）</summary>
    void ShowInfo(string message);

    /// <summary>エラーの表示</summary>
    void ShowError(string message);

    /// <summary>警告の表示（処理は続けられたが、知らせておきたいこと）</summary>
    void ShowWarning(string message);

    /// <summary>文字を1行入れてもらう。OK なら入れた文字、キャンセルなら null</summary>
    /// <param name="message">何を入れてほしいか</param>
    /// <param name="initialText">最初から入れておく文字（全部選んだ状態で開く）</param>
    string? Prompt(string message, string initialText = "");
}

public class DialogService : IDialogService
{
    private const string Caption = "DockSample";

    private static Window? Owner => Application.Current?.MainWindow;

    public string? ShowSelectFolder(string title, string? initialFolder = null)
    {
        // .NET 8 以降の WPF 標準のフォルダ選択ダイアログ
        var dialog = new OpenFolderDialog { Title = title, Multiselect = false };

        if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder))
        {
            // 今のフォルダの「親」を開き、今のフォルダを選んだ状態にする
            var parent = Path.GetDirectoryName(initialFolder.TrimEnd(Path.DirectorySeparatorChar));
            if (!string.IsNullOrEmpty(parent)) dialog.InitialDirectory = parent;
            dialog.FolderName = initialFolder;
        }

        var ok = Owner is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return ok == true ? dialog.FolderName : null;
    }

    public string? ShowOpenFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        var ok = Owner is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return ok == true ? dialog.FileName : null;
    }

    public string? ShowSaveFile(string title, string filter, string defaultFileName)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultFileName, OverwritePrompt = true };
        var ok = Owner is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return ok == true ? dialog.FileName : null;
    }

    public bool Confirm(string message) =>
        MessageDialog.Show(Owner, message, Caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning)
        == MessageBoxResult.OK;

    public bool? AskYesNoCancel(string message) =>
        MessageDialog.Show(Owner, message, Caption, MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => true,
            MessageBoxResult.No => false,
            _ => null,
        };

    public void ShowInfo(string message) =>
        MessageDialog.Show(Owner, message, Caption, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string message) =>
        MessageDialog.Show(Owner, message, Caption, MessageBoxButton.OK, MessageBoxImage.Error);

    public void ShowWarning(string message) =>
        MessageDialog.Show(Owner, message, Caption, MessageBoxButton.OK, MessageBoxImage.Warning);

    public string? Prompt(string message, string initialText = "") =>
        MessageDialog.ShowInput(Owner, message, Caption, initialText);
}
