using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockSample.Settings;

/// <summary>
/// 「キーの enum → Id（Guid）→ 中身」の表を読み書きする共通の部品。中身の型はキーで決まる（機種によって中身のクラスが違う、など）。
///
///   { "PulseGen": { "3f2a9c1e-…": { ... } }, "DcSource": { "8b7c6d5e-…": { ... } } }
///
/// ・読むとき：キーの文字列を enum にし（EnumKey.Parse。知らない名前はエラー）、TypeFor で決めた型で、その下の中身を全部読む
/// ・書くとき：中身はそれぞれ実際の型で書く。キーは enum の名前、Id は Guid.ToString()（小文字・ハイフンあり）
/// ・使うときは派生クラスを作り、TypeFor と Create だけを書く（DeviceTableConverter など）
/// </summary>
/// <typeparam name="TTable">表の型（Dictionary そのものか、SettingTable のような派生クラス）</typeparam>
/// <typeparam name="TKey">外側のキーの enum</typeparam>
/// <typeparam name="TBase">中身の基底の型</typeparam>
public abstract class KeyedTypeTableConverter<TTable, TKey, TBase> : JsonConverter<TTable>
    where TTable : Dictionary<TKey, Dictionary<Guid, TBase>>, new()
    where TKey : struct, Enum
    where TBase : class
{
    /// <summary>このキーの中身の型（TBase の派生クラス）</summary>
    protected abstract Type TypeFor(TKey key);

    /// <summary>JSON の中身が null だったときの代わり</summary>
    protected abstract TBase Create(TKey key);

    public override TTable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var result = new TTable();

        foreach (var group in doc.RootElement.EnumerateObject())       // キーの enum ごと
        {
            var key = EnumKey.Parse<TKey>(group.Name);
            var type = TypeFor(key);                                   // ← キーで中身の型を決める
            var byId = new Dictionary<Guid, TBase>();

            foreach (var item in group.Value.EnumerateObject())        // Id ごと
            {
                // GUID として読めないキーはエラーにする（捨てると、次の保存でそのデータが消えてしまうため。
                // 設定ファイルなら .bak を読むか、読み込み失敗のダイアログになる）
                if (!Guid.TryParse(item.Name, out var id))
                    throw new JsonException($"\"{group.Name}\" の中のキー \"{item.Name}\" が GUID の形ではありません。");

                byId[id] = (TBase?)item.Value.Deserialize(type, options) ?? Create(key);
            }

            result[key] = byId;
        }
        return result;
    }

    public override void Write(Utf8JsonWriter writer, TTable value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (key, byId) in value)
        {
            writer.WritePropertyName(key.ToString());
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
