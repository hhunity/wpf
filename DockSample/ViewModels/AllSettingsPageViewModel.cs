using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DockSample.Services;
using DockSample.Settings;

namespace DockSample.ViewModels;

/// <summary>
/// "All settings" page: a VS Code style list generated from the AppSettings classes, so a new
/// simple setting appears here without writing any page code.
/// Each property of a supported type (bool / string / number / enum) becomes one row.
/// The row reads its labels and limits from the property's attributes:
///   [DisplayName] title (default: the property name split into words),
///   [Description] text under the title,
///   [Range] / [Required] / [MaxLength] validation (and the spin range for numbers),
///   [SettingStep] step for numbers, [Browsable(false)] leaves the property (and what is under it) out,
///   [Choices] / [ChoicesFrom] make it a drop-down (enums are drop-downs without them).
/// The key passed to Edit is the property path ("General.AutoSave.Interval"), the same key the
/// hand-written pages use, so Undo, the dirty mark and Changed listeners treat both pages alike.
/// </summary>
public sealed partial class AllSettingsPageViewModel : SettingsPageViewModel
{
    private readonly List<SettingItemViewModel> _items;

    public AllSettingsPageViewModel(ISettingsService settings) : base("All settings", settings)
    {
        _items = SettingsSchema.CreateItems(Write);

        var view = new ListCollectionView(_items) { Filter = Matches };
        // Two levels of headers: the section (General, Appearance) and, inside it, the nested class (Auto Save)
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SettingItemViewModel.Section)));
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SettingItemViewModel.SubGroup)));
        Items = view;

        Load();
    }

    /// <summary>The rows, grouped by Section then SubGroup, and narrowed by FilterText</summary>
    public ICollectionView Items { get; }

    /// <summary>Search box. Matches the title, description, group and key</summary>
    [ObservableProperty]
    public partial string? FilterText { get; set; }

    partial void OnFilterTextChanged(string? value)
    {
        Items.Refresh();
        OnPropertyChanged(nameof(HasNoMatches));
    }

    public bool HasNoMatches => Items.IsEmpty;

    protected override void LoadFrom(AppSettings s)
    {
        foreach (var item in _items)
            item.Refresh(s);
    }

    private bool Matches(object obj)
    {
        var text = FilterText?.Trim();
        if (string.IsNullOrEmpty(text)) return true;

        var item = (SettingItemViewModel)obj;
        return Contains(item.Title) || Contains(item.Description) || Contains(item.Group) || Contains(item.Key);

        bool Contains(string? s) => s?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;
    }
}

/// <summary>
/// What one row needs to know about its setting. Path is the chain of properties from AppSettings
/// down to the value; it is walked on every read and write because Undo / Open replace Current as a whole.
/// </summary>
public sealed record SettingInfo(
    string Key,
    string Section,
    string SubGroup,
    string Title,
    string? Description,
    IReadOnlyList<PropertyInfo> Path,
    object? DefaultValue,
    IReadOnlyList<ValidationAttribute> Validators)
{
    /// <summary>"General › Auto Save" (searched by the filter)</summary>
    public string Group => SubGroup.Length == 0 ? Section : $"{Section} › {SubGroup}";

    public Type ValueType => Path[^1].PropertyType;

    public object? GetValue(AppSettings root)
    {
        object? target = root;
        foreach (var p in Path)
            target = p.GetValue(target);
        return target;
    }

    public void SetValue(AppSettings root, object? value)
    {
        object? target = root;
        foreach (var p in Path.Take(Path.Count - 1))
            target = p.GetValue(target);
        Path[^1].SetValue(target, value);
    }

    public T? GetAttribute<T>() where T : Attribute => Path[^1].GetCustomAttribute<T>();
}

/// <summary>Walks the AppSettings classes by reflection and makes one row per supported property</summary>
public static partial class SettingsSchema
{
    public static List<SettingItemViewModel> CreateItems(Action<string, Action<AppSettings>> write)
    {
        var items = new List<SettingItemViewModel>();
        Walk(typeof(AppSettings), [], new AppSettings(), items, write);
        return items;
    }

    private static void Walk(
        Type type, List<PropertyInfo> parents, object defaults,
        List<SettingItemViewModel> items, Action<string, Action<AppSettings>> write)
    {
        foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0) continue;
            if (p.GetCustomAttribute<BrowsableAttribute>() is { Browsable: false }) continue;

            List<PropertyInfo> path = [.. parents, p];

            if (IsLeaf(p))
            {
                var (section, subGroup) = GetGroups(p, parents);
                var info = new SettingInfo(
                    string.Join(".", path.Select(x => x.Name)),
                    section,
                    subGroup,
                    TitleOf(p),
                    p.GetCustomAttribute<DescriptionAttribute>()?.Description,
                    path,
                    p.GetValue(defaults),
                    [.. p.GetCustomAttributes<ValidationAttribute>()]);
                items.Add(CreateItem(info, write));
            }
            else if (IsSection(p.PropertyType) && p.GetValue(defaults) is { } child)
            {
                Walk(p.PropertyType, path, child, items, write);
            }
        }
    }

    /// <summary>
    /// Section = the top-level class (General), sub-group = the classes nested under it (Auto Save).
    /// Each part is the property's [DisplayName] or its name split into words.
    /// [Category("Section/Sub group")] on the setting overrides both.
    /// </summary>
    private static (string Section, string SubGroup) GetGroups(PropertyInfo p, List<PropertyInfo> parents)
    {
        if (p.GetCustomAttribute<CategoryAttribute>()?.Category is { } category)
        {
            var parts = category.Split('/', 2, StringSplitOptions.TrimEntries);
            return (parts[0], parts.Length > 1 ? parts[1] : "");
        }

        if (parents.Count == 0) return ("Other", "");
        return (TitleOf(parents[0]), string.Join(" › ", parents.Skip(1).Select(TitleOf)));
    }

    private static string TitleOf(PropertyInfo p) =>
        p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? ToWords(p.Name);

    private static bool IsLeaf(PropertyInfo p)
    {
        var t = p.PropertyType;
        return t == typeof(bool) || t == typeof(string) || t.IsEnum || IsNumber(t) || HasChoices(p);
    }

    private static bool HasChoices(PropertyInfo p) =>
        p.IsDefined(typeof(ChoicesAttribute)) || p.IsDefined(typeof(ChoicesFromAttribute));

    private static bool IsNumber(Type t) =>
        t == typeof(int) || t == typeof(long) || t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    // A plain settings class to look inside. Collections and generic tables are skipped:
    // their public properties (Count, Capacity...) are not settings.
    private static bool IsSection(Type t) =>
        t.IsClass && !t.IsGenericType && !typeof(IEnumerable).IsAssignableFrom(t);

    private static SettingItemViewModel CreateItem(SettingInfo info, Action<string, Action<AppSettings>> write)
    {
        var t = info.ValueType;
        if (ChoiceSettingItem.FindSource(info) is { } choices) return new ChoiceSettingItem(info, write, choices);
        if (t == typeof(bool)) return new BoolSettingItem(info, write);
        if (t == typeof(string)) return new TextSettingItem(info, write);
        return new NumberSettingItem(info, write);
    }

    /// <summary>"AutoSave" → "Auto Save" (the same way VS Code turns setting ids into titles)</summary>
    public static string ToWords(string name) => WordBoundary().Replace(name, " ");

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}

/// <summary>
/// One row of the "All settings" page. The View picks the editor by the concrete type
/// (BoolSettingItem → CheckBox and so on), so a new kind of editor is a new subclass plus a DataTemplate.
/// </summary>
public abstract partial class SettingItemViewModel : ObservableObject, INotifyDataErrorInfo
{
    private readonly Action<string, Action<AppSettings>> _write;
    private List<string> _errors = [];

    protected SettingItemViewModel(SettingInfo info, Action<string, Action<AppSettings>> write)
    {
        Info = info;
        _write = write;
    }

    protected SettingInfo Info { get; }

    public string Key => Info.Key;
    public string Section => Info.Section;
    public string SubGroup => Info.SubGroup;
    public string Group => Info.Group;
    public string Title => Info.Title;
    public string? Description => Info.Description;

    /// <summary>The check box shows the description as its label (as VS Code does), so the row hides its own copy</summary>
    public virtual bool DescriptionInEditor => false;

    /// <summary>Differs from the value in a fresh AppSettings (the blue bar and the reset button)</summary>
    public bool IsModified => !Equals(SettingValue, Info.DefaultValue);

    /// <summary>The current value as stored in AppSettings (converted back from the editor's type)</summary>
    protected abstract object? SettingValue { get; }

    /// <summary>Settings → row, without writing back</summary>
    public abstract void Refresh(AppSettings s);

    [RelayCommand]
    private void Reset() => ResetToDefault();

    protected abstract void ResetToDefault();

    /// <summary>Row → settings (through ISettingsService.Edit, so Undo and the dirty mark follow)</summary>
    protected void Write() =>
        _write(Key, s => Info.SetValue(s, SettingValue));

    // ---- validation: the setting's own DataAnnotations, shown under the editor ----

    public bool HasErrors => _errors.Count > 0;

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    public IEnumerable GetErrors(string? propertyName) => _errors;

    protected void Validate()
    {
        if (Info.Validators.Count == 0) return;

        var results = new List<ValidationResult>();
        var context = new ValidationContext(this) { DisplayName = Title, MemberName = Info.Path[^1].Name };
        Validator.TryValidateValue(SettingValue!, context, results, Info.Validators);
        var errors = results.Select(r => r.ErrorMessage ?? "").ToList();

        if (errors.SequenceEqual(_errors)) return;
        _errors = errors;
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs("Value"));
        OnPropertyChanged(nameof(HasErrors));
    }
}

/// <summary>A row whose editor binds to Value of type T</summary>
public abstract class SettingItemViewModel<T>(SettingInfo info, Action<string, Action<AppSettings>> write)
    : SettingItemViewModel(info, write)
{
    private T _value = default!;
    private bool _refreshing;

    public T Value
    {
        get => _value;
        set
        {
            if (!SetProperty(ref _value, value)) return;
            Validate();
            OnPropertyChanged(nameof(IsModified));
            if (!_refreshing) Write();
        }
    }

    protected override object? SettingValue => ToSetting(_value);

    public override void Refresh(AppSettings s)
    {
        _refreshing = true;
        try
        {
            OnRefreshing(s);
            Value = FromSetting(Info.GetValue(s));
            Validate();   // also on the first load, when Value may not have changed
        }
        finally
        {
            _refreshing = false;
        }
    }

    protected override void ResetToDefault() => Value = FromSetting(Info.DefaultValue);

    /// <summary>Called by Refresh before Value is set, while writes are still suppressed</summary>
    protected virtual void OnRefreshing(AppSettings s) { }

    protected virtual T FromSetting(object? value) => (T)value!;

    protected virtual object? ToSetting(T value) => value;
}

public sealed class BoolSettingItem(SettingInfo info, Action<string, Action<AppSettings>> write)
    : SettingItemViewModel<bool>(info, write)
{
    public override bool DescriptionInEditor => true;
}

public sealed class TextSettingItem(SettingInfo info, Action<string, Action<AppSettings>> write)
    : SettingItemViewModel<string>(info, write)
{
    protected override string FromSetting(object? value) => value as string ?? "";
}

/// <summary>Any numeric type. The editor (NumericUpDown) works in double, so the value is converted on the way in and out</summary>
public sealed class NumberSettingItem : SettingItemViewModel<double>
{
    public NumberSettingItem(SettingInfo info, Action<string, Action<AppSettings>> write) : base(info, write)
    {
        var isInteger = info.ValueType == typeof(int) || info.ValueType == typeof(long);

        if (info.GetAttribute<RangeAttribute>() is { } range)
        {
            Minimum = Convert.ToDouble(range.Minimum, CultureInfo.InvariantCulture);
            Maximum = Convert.ToDouble(range.Maximum, CultureInfo.InvariantCulture);
        }
        else if (info.ValueType == typeof(int))
        {
            Minimum = int.MinValue;
            Maximum = int.MaxValue;
        }

        Increment = info.GetAttribute<SettingStepAttribute>()?.Step ?? 1;
        DecimalPlaces = isInteger ? 0 : ((decimal)Increment).Scale;
    }

    public double Minimum { get; } = double.MinValue;
    public double Maximum { get; } = double.MaxValue;
    public double Increment { get; }
    public int DecimalPlaces { get; }

    protected override double FromSetting(object? value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

    protected override object? ToSetting(double value) =>
        Convert.ChangeType(value, Info.ValueType, CultureInfo.InvariantCulture);
}

/// <summary>
/// Drop-down. The choices come from [Choices] (fixed values), [ChoicesFrom] (an ISettingChoices class,
/// asked again on every refresh) or, for an enum, its values with [Description] as the label.
/// </summary>
public sealed class ChoiceSettingItem(
    SettingInfo info, Action<string, Action<AppSettings>> write, Func<AppSettings, IEnumerable<SettingChoice>> source)
    : SettingItemViewModel<object?>(info, write)
{
    private IReadOnlyList<SettingChoice> _options = [];

    public IReadOnlyList<SettingChoice> Options
    {
        get => _options;
        private set => SetProperty(ref _options, value);
    }

    /// <summary>Where the choices of this setting come from, or null if it is not a drop-down</summary>
    public static Func<AppSettings, IEnumerable<SettingChoice>>? FindSource(SettingInfo info)
    {
        if (info.GetAttribute<ChoicesAttribute>() is { } fixedChoices)
        {
            var list = fixedChoices.Values.Select(v => new SettingChoice(v, v.ToString() ?? "")).ToList();
            return _ => list;
        }

        if (info.GetAttribute<ChoicesFromAttribute>() is { } from)
        {
            var provider = (ISettingChoices)Activator.CreateInstance(from.Source)!;
            return provider.GetChoices;
        }

        var type = info.ValueType;
        if (type.IsEnum)
        {
            var list = Enum.GetValues(type).Cast<object>().Select(v => new SettingChoice(
                v,
                type.GetField(v.ToString()!)?.GetCustomAttribute<DescriptionAttribute>()?.Description
                    ?? SettingsSchema.ToWords(v.ToString()!))).ToList();
            return _ => list;
        }

        return null;
    }

    protected override void OnRefreshing(AppSettings s)
    {
        var options = source(s).ToList();

        // A stored value that is no longer offered (its device was removed, the file was edited by hand...)
        // stays as it is and is shown as such, instead of the drop-down going blank or rewriting it.
        var current = Info.GetValue(s);
        if (!options.Any(o => Equals(o.Value, current)))
            options.Add(new SettingChoice(current, $"{current} (not available)"));

        // Replacing ItemsSource makes the ComboBox re-select and may push a null back,
        // so keep the old list when nothing changed (Refresh also runs after every edit elsewhere).
        if (!options.SequenceEqual(Options))
            Options = options;
    }
}
