namespace DockSample.Settings;

/// <summary>
/// Step of a numeric setting on the generated "All settings" page (spin buttons, arrow keys, wheel).
/// The number of decimal places shown follows the step (0.5 → 1 place). Without it, the step is 1.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SettingStepAttribute(double step) : Attribute
{
    public double Step { get; } = step;
}
