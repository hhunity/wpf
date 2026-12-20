using System.Collections;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DockSample.ViewModels;

/// <summary>One error or warning on a property, as stored by <see cref="ValidatingObject"/>.</summary>
/// <param name="PropertyName">The property it belongs to. The error list focuses the input bound to it.</param>
/// <param name="Label">Where it is, as shown in the error list (e.g. "名前"). Falls back to the property name.</param>
/// <param name="Message">The text shown under the input and in the error list.</param>
/// <param name="Severity">Errors block saving and show badges; warnings are only listed.</param>
public sealed record FieldIssue(string PropertyName, string Label, string Message, IssueSeverity Severity);

/// <summary>
/// Base for view models that report input errors: panes and settings pages.
///
/// Everything error-related is derived from the single store filled by <see cref="SetError"/>:
/// the red frame on inputs (INotifyDataErrorInfo), the error list, and the badges on buttons and tabs.
/// We don't use ObservableValidator: it can't be combined with PaneViewModel (single inheritance),
/// has no warnings, and gives no way to add an error that isn't a validation attribute
/// (duplicate names, rules that look at other data).
/// </summary>
public abstract class ValidatingObject : ObservableObject, INotifyDataErrorInfo
{
    private readonly Dictionary<string, FieldIssue> _issues = new();

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    /// <summary>Current errors and warnings, one per property.</summary>
    public IReadOnlyCollection<FieldIssue> Issues => _issues.Values;

    /// <summary>
    /// Whether there is an error (warnings don't count). Drives the badges, and the error list rebuilds
    /// when this raises PropertyChanged. Virtual so the error list pane can show the badge for other panes' errors.
    /// </summary>
    public virtual bool HasErrors => HasOwnErrors;

    private bool HasOwnErrors => _issues.Values.Any(i => i.Severity == IssueSeverity.Error);

    // Implemented explicitly so that overriding HasErrors for the badge doesn't tell WPF that inputs are invalid.
    bool INotifyDataErrorInfo.HasErrors => HasOwnErrors;

    /// <summary>Messages for the red frame. Warnings are left out: they shouldn't look like invalid input.</summary>
    public IEnumerable GetErrors(string? propertyName) =>
        _issues.Values
            .Where(i => i.Severity == IssueSeverity.Error && (string.IsNullOrEmpty(propertyName) || i.PropertyName == propertyName))
            .Select(i => i.Message)
            .ToList();

    /// <summary>
    /// Sets or clears (message = null) the issue on a property. Call it from OnXxxChanged with the rule written in code.
    /// One issue per property: a new message replaces the old one.
    /// </summary>
    /// <param name="propertyName">The property the input is bound to; the error list jumps to that input.</param>
    /// <param name="message">The message, or null when the value is fine.</param>
    /// <param name="label">Shown as the location in the error list. Omit to use the property name.</param>
    /// <param name="severity">Error (default) or warning.</param>
    protected void SetError(string propertyName, string? message, string? label = null, IssueSeverity severity = IssueSeverity.Error)
    {
        var issue = message is null ? null : new FieldIssue(propertyName, label ?? propertyName, message, severity);
        _issues.TryGetValue(propertyName, out var old);
        if (old == issue) return;   // unchanged: avoid rebuilding the error list on every keystroke

        if (issue is null) _issues.Remove(propertyName);
        else _issues[propertyName] = issue;

        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
        // Raised even when the value stays the same, because the error list rebuilds on this notification.
        OnPropertyChanged(nameof(HasErrors));
    }

    /// <summary>Whether the property currently has an error (e.g. to skip writing an invalid value to the settings).</summary>
    protected bool HasError(string propertyName) =>
        _issues.TryGetValue(propertyName, out var issue) && issue.Severity == IssueSeverity.Error;
}
