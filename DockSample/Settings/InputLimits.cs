namespace DockSample.Settings;

/// <summary>
/// 入力の上限。画面（TextBox の MaxLength。XAML からは {x:Static settings:InputLimits.NameLength}）と、
/// ViewModel の確かめの両方で同じ値を使うため、ここに1つだけ書く（XAML のリソースにすると、コードから読めない）
/// </summary>
public static class InputLimits
{
    /// <summary>名前（ユーザー名、波形の名前など）の最大の文字数</summary>
    public const int NameLength = 20;
}
