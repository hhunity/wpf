using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace DockSample.Converters;

/// <summary>
/// DataGrid の列が「セルを編集モードにして入力する」列なら true。
/// テンプレート列は、編集用のテンプレートがあるときだけ true にする。
/// 編集用のテンプレートがないテンプレート列（チェックボックス・ボタンを直接置いた列）は、
/// IsReadOnly が false でも編集モードにならないので、鉛筆の印を出すと紛らわしいため
/// </summary>
public class EditableColumnConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        DataGridTemplateColumn c => c.CellEditingTemplate is not null || c.CellEditingTemplateSelector is not null,
        DataGridColumn => true,
        _ => false,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
