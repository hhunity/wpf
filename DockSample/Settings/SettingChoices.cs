namespace DockSample.Settings;

/// <summary>One entry of a drop-down on the "All settings" page: the value stored in AppSettings and the text shown</summary>
public sealed record SettingChoice(object? Value, string Name);

/// <summary>
/// Choices that are only known at run time (device names, existing items...).
/// Receives the current settings, so the list can depend on other data; it is asked again
/// whenever the settings are reloaded or changed elsewhere.
/// </summary>
public interface ISettingChoices
{
    IEnumerable<SettingChoice> GetChoices(AppSettings settings);
}

/// <summary>Shows the setting as a drop-down of fixed values (the text shown is the value itself)</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ChoicesAttribute(params object[] values) : Attribute
{
    public IReadOnlyList<object> Values { get; } = values;
}

/// <summary>
/// Shows the setting as a drop-down filled by <paramref name="source"/>, a class implementing
/// ISettingChoices with a parameterless constructor.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ChoicesFromAttribute(Type source) : Attribute
{
    public Type Source { get; } = source;
}

/// <summary>
/// Device names: the devices the app knows (DeviceTypes) and any other device found in the
/// waveform file, so a device the app has no editor for can still be picked while its data is there.
/// </summary>
public sealed class DeviceNameChoices : ISettingChoices
{
    public IEnumerable<SettingChoice> GetChoices(AppSettings settings) =>
        DeviceTypes.Names
            .Concat(settings.Waveforms.Waveforms.Keys)
            .Distinct()
            .Select(name => new SettingChoice(name, name))
            .Prepend(new SettingChoice("", "(None)"));
}
