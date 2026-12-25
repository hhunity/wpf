using System.Globalization;
using System.Reflection;

namespace DockSample.Services;

/// <summary>
/// アプリのバージョンとビルドの情報（About に出す）。
/// 値はビルドのときに Directory.Build.props が exe に書き込んだもの：
///   ・製品バージョン（InformationalVersion）：1.0.0+コミットの印（.NET SDK が自動で付ける）
///   ・ビルドした日時：AssemblyMetadata の BuildDate（UTC）
/// </summary>
public static class AppInfo
{
    private static readonly Assembly Entry = Assembly.GetEntryAssembly() ?? typeof(AppInfo).Assembly;

    private static readonly string Informational =
        Entry.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    /// <summary>製品のバージョン（1.0.0。+ より前）</summary>
    public static string Version => Informational.Split('+')[0];

    /// <summary>ビルドしたコミットの印（先頭 7 文字。git のないところでビルドしたなら null）</summary>
    public static string? Commit => Informational.Split('+') is [_, var hash, ..] && hash.Length > 0 ? hash[..Math.Min(7, hash.Length)] : null;

    /// <summary>ビルドした日時（読めなければ null）</summary>
    public static DateTimeOffset? BuildDate =>
        Entry.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value is { } text
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;

    /// <summary>About に出す文（ビルドした日時は、見る人に分かりやすいよう PC の時刻に直して出す）</summary>
    public static string Describe()
    {
        var lines = new List<string> { "DockSample", $"Version: {Version}" };
        if (Commit is { } commit) lines.Add($"Commit: {commit}");
        if (BuildDate is { } date)
        {
            var local = date.ToLocalTime();
            lines.Add($"Built: {local:yyyy-MM-dd HH:mm:ss} (UTC{local:zzz})");
        }
        return string.Join("\n", lines);
    }
}
