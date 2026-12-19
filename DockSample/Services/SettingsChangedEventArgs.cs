namespace DockSample.Services;

/// <summary>
/// Raised by <see cref="ISettingsService.Changed"/> after an Edit.
/// Key is the location of the data in AppSettings (e.g. "General.UserName", "Items.{id}.Name"),
/// so listeners depend on the data, not on which pane happened to change it.
/// </summary>
public sealed class SettingsChangedEventArgs(string key, object? source) : EventArgs
{
    /// <summary>Where in AppSettings the change happened (dot-separated path)</summary>
    public string Key { get; } = key;

    /// <summary>Who made the change (usually the ViewModel). Listeners compare it with themselves to skip their own edits</summary>
    public object? Source { get; } = source;

    /// <summary>
    /// True if Key is <paramref name="path"/> itself or something under it.
    /// Matches on whole segments so "General.Device" does not match "General.DeviceName".
    /// </summary>
    public bool Is(string path) =>
        Key == path || (Key.StartsWith(path, StringComparison.Ordinal) && Key.Length > path.Length && Key[path.Length] == '.');
}
