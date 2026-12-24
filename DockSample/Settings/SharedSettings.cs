using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockSample.Settings;

/// <summary>Id と名前を持つもの（名前の重複チェックや、名前の付け直しを共通で使うため）</summary>
public interface INamedItem
{
    Guid Id { get; }
    string Name { get; set; }
}

/// <summary>INamedItem の一覧に対する共通の操作</summary>
public static class NamedItemListExtensions
{
    public static T? FindById<T>(this IEnumerable<T> items, Guid id) where T : class, INamedItem =>
        items.FirstOrDefault(x => x.Id == id);

    /// <summary>その名前がすでに使われているか（前後の空白は無視。except は自分自身を除くとき用）</summary>
    public static bool IsNameUsed<T>(this IEnumerable<T> items, string name, Guid? except = null) where T : INamedItem =>
        items.Any(x => x.Id != except && x.Name.Trim() == name.Trim());

    /// <summary>名前を変える（見つからない・名前が重複するなら何もせず false）</summary>
    public static bool Rename<T>(this IEnumerable<T> items, Guid id, string newName) where T : class, INamedItem
    {
        var item = items.FindById(id);
        if (item is null || items.IsNameUsed(newName, except: id)) return false;
        item.Name = newName.Trim();
        return true;
    }

    /// <summary>使われていない名前を作る（"設定", "設定 2", "設定 3" …）</summary>
    public static string MakeUniqueName<T>(this IEnumerable<T> items, string baseName) where T : INamedItem
    {
        if (!items.IsNameUsed(baseName)) return baseName;
        for (var i = 2; ; i++)
        {
            var name = $"{baseName} {i}";
            if (!items.IsNameUsed(name)) return name;
        }
    }
}

/// <summary>全デバイス共通の設定項目 1 つ（名前を変えても値との対応が切れないように Id で結ぶ）</summary>
public class SettingEntry : INamedItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
}

/// <summary>
/// 値の表：デバイス名 → 設定の Id → 値。
/// デバイス名は決まった値なので enum にする。どの enum でも使えるよう、型引数 TKey で渡す（SettingTable&lt;DeviceKind, DeviceData&gt;）。
///
///   {
///     "PulseGen": { "3f2a9c1e-…": { ... }, "8b7c6d5e-…": { ... } },
///     "DcSource": { "3f2a9c1e-…": { ... } }
///   }
/// </summary>
public class SettingTable<TKey, T> : Dictionary<TKey, Dictionary<Guid, T>>
    where TKey : struct, Enum
    where T : class
{
    // ---- 1 つだけ ----

    public T? Get(TKey device, Guid id) =>
        TryGetValue(device, out var byId) && byId.TryGetValue(id, out var v) ? v : null;

    /// <summary>そのデバイスの、その設定に値を入れる（デバイスがなければ作る。すでにあれば上書き）</summary>
    public void Set(TKey device, Guid id, T value)
    {
        if (!TryGetValue(device, out var byId)) this[device] = byId = new();
        byId[id] = value;
    }

    /// <summary>そのデバイスの、その設定の値を消す（消せたら true）</summary>
    public bool Remove(TKey device, Guid id) =>
        TryGetValue(device, out var byId) && byId.Remove(id);

    // ---- 全デバイス ----

    /// <summary>全デバイスに、その設定の値を入れる（create にはデバイス名が渡される。すでにあれば残す）</summary>
    public void AddSetting(Guid id, Func<TKey, T> create)
    {
        foreach (var (device, byId) in this) byId.TryAdd(id, create(device));
    }

    /// <summary>全デバイスから、その設定の値を消す</summary>
    public void RemoveSetting(Guid id)
    {
        foreach (var byId in Values) byId.Remove(id);
    }

    // ---- デバイス単位 ----

    /// <summary>デバイスを足し、渡された設定すべての値を入れる（すでにあれば残す）</summary>
    public void AddDevice(TKey device, IEnumerable<Guid> ids, Func<TKey, T> create)
    {
        if (!TryGetValue(device, out var byId)) this[device] = byId = new();
        foreach (var id in ids) byId.TryAdd(id, create(device));
    }

    /// <summary>デバイスを丸ごと消す</summary>
    public bool RemoveDevice(TKey device) => Remove(device);
}

/// <summary>
/// 全デバイス共通の設定項目（Entries）と、デバイスごとの値（Contents）。
/// 項目を足す・消すと、全デバイスの値もそろって増える・減る。
/// 作り方（create）は引数で渡す（JSON から読み込んだインスタンスには、作り方を持たせられないため）。
/// </summary>
/// <typeparam name="TKey">デバイス名の enum</typeparam>
/// <typeparam name="T">値の型</typeparam>
public class SharedSettings<TKey, T>
    where TKey : struct, Enum
    where T : class
{
    /// <summary>設定項目の一覧（並び順もこの順）</summary>
    public List<SettingEntry> Entries { get; set; } = new();

    /// <summary>デバイス名 → 設定の Id → 値</summary>
    public SettingTable<TKey, T> Contents { get; set; } = new();

    /// <summary>設定項目を足し、全デバイスにその値を作る</summary>
    public SettingEntry AddEntry(Func<TKey, T> create, string baseName = "設定")
    {
        var entry = new SettingEntry { Name = Entries.MakeUniqueName(baseName) };
        Entries.Add(entry);
        Contents.AddSetting(entry.Id, create);
        return entry;
    }

    /// <summary>設定項目を消し、全デバイスからその値も消す</summary>
    public void RemoveEntry(Guid id)
    {
        Entries.RemoveAll(e => e.Id == id);
        Contents.RemoveSetting(id);
    }

    /// <summary>デバイスを足し、今ある設定項目すべての値を作る</summary>
    public void AddDevice(TKey device, Func<TKey, T> create) =>
        Contents.AddDevice(device, Entries.Select(e => e.Id), create);
}

/// <summary>
/// SettingTable&lt;DeviceKind, DeviceData&gt; を読み書きする（中身の型をデバイス名で決める。DeviceTypes の表）。
/// SettingTable はジェネリックなので、属性ではなく JsonSerializerOptions.Converters に登録して使う。
/// </summary>
public class DeviceSettingTableConverter : JsonConverter<SettingTable<DeviceKind, DeviceData>>
{
    public override SettingTable<DeviceKind, DeviceData> Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var result = new SettingTable<DeviceKind, DeviceData>();

        foreach (var device in doc.RootElement.EnumerateObject())      // デバイスごと
        {
            var kind = EnumKey.Parse<DeviceKind>(device.Name);
            var type = DeviceTypes.For(kind);                          // ← デバイス名で型を決める
            var byId = new Dictionary<Guid, DeviceData>();

            foreach (var item in device.Value.EnumerateObject())       // 設定の Id ごと
            {
                if (!Guid.TryParse(item.Name, out var id)) continue;   // Id として読めないキーは捨てる
                byId[id] = (DeviceData?)item.Value.Deserialize(type, options)
                           ?? DeviceTypes.Create(kind);
            }
            result[kind] = byId;
        }
        return result;
    }

    public override void Write(Utf8JsonWriter writer, SettingTable<DeviceKind, DeviceData> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (device, byId) in value)
        {
            writer.WritePropertyName(device.ToString());
            writer.WriteStartObject();
            foreach (var (id, data) in byId)
            {
                writer.WritePropertyName(id.ToString());
                JsonSerializer.Serialize(writer, data, data.GetType(), options);   // 実際の型で書く
            }
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }
}
