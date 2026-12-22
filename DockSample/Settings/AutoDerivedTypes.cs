using System.Reflection;
using System.Text.Json.Serialization.Metadata;

namespace DockSample.Settings;

/// <summary>
/// 設定のデータの abstract なクラスに、派生クラスを自動で登録する（JsonSerializerOptions.TypeInfoResolver の Modifiers に入れる）。
///
/// System.Text.Json は、プロパティに書いた型（宣言の型）の分しか書き出さない。
/// 宣言が abstract な基底クラスだと、派生クラスにしかない値が書かれず、読むときも基底クラスを作れずに失敗する。
/// 本来は基底クラスに [JsonPolymorphic] と派生クラスごとの [JsonDerivedType] を書くが、
/// 派生クラスを増やすたびに書き足すのは忘れやすいので、ここで探して登録する。
///
/// ・対象：この名前空間（DockSample.Settings）の abstract なクラス。派生クラスは同じアセンブリから探す
/// ・JSON には "$type": "クラス名" が付く。クラス名を変えると前に保存したファイルが読めなくなるので、変えるときは
///   基底クラスに [JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")] と
///   [JsonDerivedType(typeof(新しい名前), "前の名前")] を書いて目印を固定する
/// ・[JsonPolymorphic] を書いてあるクラス（ItemDetailsData など）は、書いてある方を使う（ここでは触らない）
/// ・DeviceData は、表の変換クラス（DeviceTableConverter など）がデバイス名で型を決めて、実際の型で読み書きするので、
///   登録されても JSON は変わらない（宣言が DeviceData のまま書かれる所がないため）
/// </summary>
public static class AutoDerivedTypes
{
    /// <summary>
    /// JSON に付ける、型の目印のキー。System.Text.Json の標準の名前。
    /// "kind" のような普通の名前だと、派生クラスに同じ名前のプロパティ（Kind）があるときに、目印とプロパティの2つが書かれてしまう。
    /// $ で始まる名前は C# のプロパティ名にできないので重ならない
    /// </summary>
    public const string DiscriminatorName = "$type";

    public static void Modify(JsonTypeInfo info)
    {
        var type = info.Type;
        if (info.Kind != JsonTypeInfoKind.Object || !type.IsAbstract || type.IsInterface
            || type.Namespace != typeof(AutoDerivedTypes).Namespace
            || info.PolymorphismOptions is not null)   // [JsonPolymorphic] を書いてある
        {
            return;
        }

        var derived = FindDerived(type);
        if (derived.Count == 0) return;

        info.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = DiscriminatorName };
        foreach (var t in derived)
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(t, t.Name));
    }

    // 名前の順に並べる（毎回同じ順で登録するため）。ジェネリックの定義そのものは作れないので除く
    private static List<Type> FindDerived(Type baseType) =>
        GetLoadableTypes(baseType.Assembly)
            .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && baseType.IsAssignableFrom(t))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

    // 読み込めない型があっても、読めた分だけで続ける
    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.OfType<Type>();
        }
    }
}
