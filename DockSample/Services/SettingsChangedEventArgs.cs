namespace DockSample.Services;

/// <summary>
/// <see cref="ISettingsService.Changed"/> で、Edit のあとに渡される。
/// Key は AppSettings の中のデータの場所（例："General.UserName"、"Items.{id}.Name"）。
/// 受ける側は、どのペインが変えたかではなく、どのデータが変わったかで判断する。
/// </summary>
public sealed class SettingsChangedEventArgs(string key, object? source) : EventArgs
{
    /// <summary>AppSettings の中の、変わった場所（. 区切り）</summary>
    public string Key { get; } = key;

    /// <summary>変えたのは誰か（普通は ViewModel）。受ける側は自分と比べて、自分の変更を読み飛ばす</summary>
    public object? Source { get; } = source;

    /// <summary>
    /// Key が <paramref name="path"/> そのもの、またはその下なら true。
    /// . で区切った単位で比べるので、"General.Device" は "General.DeviceName" に当たらない。
    /// </summary>
    public bool Is(string path) =>
        Key == path || (Key.StartsWith(path, StringComparison.Ordinal) && Key.Length > path.Length && Key[path.Length] == '.');
}
