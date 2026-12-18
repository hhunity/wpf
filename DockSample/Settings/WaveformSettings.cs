using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockSample.Settings;

/// <summary>
/// waveforms.json 全体。
///
///   {
///     "waveforms": {
///       "PulseGen": {                     ← デバイス名（これで中身の型が決まる。DeviceTypes の表）
///         "3f2a9c1e-5b7d-4e8a-9f01-2c3d4e5f6a7b": {   ← uuid（GUID の形。Guid で持つ）
///           "name": "出力1",              ← 表示名（どの機種にもある。DeviceData.Name）
///           "pulseCollection": [ { "name": "パルス0", "segmentCollection": [ ... ] } ]
///         }
///       }
///     }
///   }
///
/// JSON のキーの綴りは [JsonPropertyName] で実際のファイルに合わせる。
/// どのクラスにも [JsonExtensionData] を付けてあるので、ここに書いていない項目も保存時にそのまま書き戻される。
/// </summary>
public class WaveformFile
{
    /// <summary>デバイス名 → uuid → 中身（デバイス名によって型が違う）</summary>
    [JsonPropertyName("waveforms")]
    [JsonConverter(typeof(DeviceTableConverter))]
    public Dictionary<string, Dictionary<Guid, DeviceData>> Waveforms { get; set; } = new();

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>
/// uuid 1つ分の中身の親（型は DeviceTypes の表で決まるので、ここには型の目印などは付けない）。
/// どの機種も、共通の項目（Name など）はここに書く。派生クラスには自動で付く。
/// </summary>
public abstract class DeviceData
{
    /// <summary>表示名（グラフペインの一覧などに出す）。JSON ではいつも先頭に書く</summary>
    [JsonPropertyName("name"), JsonPropertyOrder(-1)]
    public string Name { get; set; } = "";

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>パルスを持つ機種</summary>
public class WaveformData : DeviceData, IJsonOnDeserialized
{
    /// <summary>
    /// 画面から新しく作るとき用：パルス1つ（セグメント1つ）を持った状態。初期電圧は WaveformLimits の初期値。読み込みでは使われない
    /// </summary>
    public static WaveformData CreateNew(WaveformLimits limits) =>
        new() { RestingVoltage = limits.SnapVoltage(limits.DefaultRestingVoltage), Pulses = { PulseData.CreateNew(limits) } };

    /// <summary>時間 0 での電圧（V）。最初のセグメントはこの電圧から始まる</summary>
    [JsonPropertyName("restingVoltage")]
    public double RestingVoltage { get; set; }

    [JsonPropertyName("pulseCollection")]
    public List<PulseData> Pulses { get; set; } = new();

    /// <summary>
    /// 読み込んだ直後に呼ばれる。前の形式（スルーレート slewRate と、到達時間＋保持時間の duration）のセグメントを、
    /// 今の形式（到達時間 rampTime と保持時間 holdTime）に直す。
    /// 到達時間 = 前の電圧（最初は restingVoltage）との差 ÷ スルーレート（duration を超えたら duration まで）、保持時間 = duration − 到達時間。
    /// 直したあとは前の項目を消すので、次に保存したときは今の形式だけが書かれる
    /// </summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        var v = RestingVoltage;
        foreach (var seg in Pulses.SelectMany(p => p.Segments))
        {
            if (seg.LegacyDuration is { } duration && seg.RampTime == 0 && seg.HoldTime == 0)
            {
                var dv = Math.Abs(seg.TargetVoltage - v);
                var ramp = seg.LegacySlewRate is { } rate && rate > 0 && dv > 0
                    ? TimeUnit.UsToNs(dv / rate)   // スルーレートは V/µs なので µs → ns
                    : 0;
                seg.RampTime = Math.Min(Math.Max(0, ramp), Math.Max(0, duration));
                seg.HoldTime = Math.Max(0, duration - seg.RampTime);
            }

            seg.LegacySlewRate = null;
            seg.LegacyDuration = null;
            v = seg.TargetVoltage;
        }
    }
}

/// <summary>DC の機種：Hi / Low / Zero の信号を順に並べた矩形波</summary>
public class DcSourceData : DeviceData
{
    /// <summary>画面から新しく作るとき用：信号1つを持った状態。読み込みでは使われない</summary>
    public static DcSourceData CreateNew(WaveformLimits limits) => new() { Signals = { DcSignal.CreateNew(limits) } };

    /// <summary>信号の並び（先頭から順に出す）</summary>
    [JsonPropertyName("signals")]
    public List<DcSignal> Signals { get; set; } = new();

    // 以下は最初に仮で作った項目（グラフには使っていない。編集欄で使っている）
    [JsonPropertyName("voltage")] public double Voltage { get; set; }
    [JsonPropertyName("limitCurrent")] public double LimitCurrent { get; set; }
}

/// <summary>
/// DC の信号1つ：レベル（"Hi" / "Low" / "Zero" の文字）と、その長さ（ns）。
/// レベルは文字のまま持つ（知らない文字が入っていても読み込みで失敗せず、そのまま書き戻せるように）。電圧への変換は DcLevel
/// </summary>
public class DcSignal
{
    /// <summary>新しい信号の初期値（Hi・時間は WaveformLimits の初期値を保持時間の刻み・範囲に合わせたもの）</summary>
    public static DcSignal CreateNew(WaveformLimits limits) =>
        new() { Level = DcLevel.Hi, Duration = TimeUnit.UsToNs(limits.SnapHoldTimeUs(limits.DefaultDcSignalTimeUs)) };

    [JsonPropertyName("level")]
    public string Level { get; set; } = DcLevel.Zero;

    /// <summary>長さ（ns。画面では µs で見せる）</summary>
    [JsonPropertyName("duration")]
    public double Duration { get; set; }

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>DC の信号のレベル（ファイルに書かれる文字）と電圧</summary>
public static class DcLevel
{
    public const string Hi = "Hi";
    public const string Low = "Low";
    public const string Zero = "Zero";

    /// <summary>レベルの文字 → 電圧（大文字小文字は区別しない。知らない文字は 0V）</summary>
    public static double ToVoltage(string level) => level.Trim().ToLowerInvariant() switch
    {
        "hi" or "high" => 2,
        "low" => -2,
        _ => 0,   // "zero" と、知らない文字
    };
}

/// <summary>表にないデバイス名の中身（項目は全部 Extra に入り、保存時にそのまま書き戻される）</summary>
public class UnknownDeviceData : DeviceData { }

/// <summary>パルス1つ（セグメントの並び）</summary>
public class PulseData
{
    /// <summary>新しいパルス：セグメント1つを持った状態（パルスにはセグメントが必ず1つ以上ある）。名前は並び順で付け直される</summary>
    public static PulseData CreateNew(WaveformLimits limits) => new() { Segments = { SegmentData.CreateNew(limits) } };

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("segmentCollection")]
    public List<SegmentData> Segments { get; set; } = new();

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>
/// セグメント1つ：前の電圧から TargetVoltage まで RampTime かけて直線で変わり、そのあと HoldTime の間その電圧を保つ。
/// 単位：TargetVoltage は V、RampTime と HoldTime は ns（ファイルのまま）。画面（グラフ・表）では時間を µs で見せる。換算は TimeUnit。
/// 値の範囲と刻みは WaveformLimits（3つそれぞれにかかる）
/// </summary>
public class SegmentData
{
    /// <summary>新しいセグメントの初期値（WaveformLimits の初期値を、それぞれの刻み・範囲に合わせたもの）</summary>
    public static SegmentData CreateNew(WaveformLimits limits) => new()
    {
        Name = "segment",
        TargetVoltage = limits.SnapVoltage(limits.DefaultTargetVoltage),
        RampTime = TimeUnit.UsToNs(limits.SnapRampTimeUs(limits.DefaultRampTimeUs)),
        HoldTime = TimeUnit.UsToNs(limits.SnapHoldTimeUs(limits.DefaultHoldTimeUs)),
    };

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>目標電圧（V）</summary>
    [JsonPropertyName("targetVoltage")]
    public double TargetVoltage { get; set; }

    /// <summary>到達時間（ns）：前の電圧から目標電圧まで変わるのにかける時間</summary>
    [JsonPropertyName("rampTime")]
    public double RampTime { get; set; }

    /// <summary>保持時間（ns）：目標電圧に着いてから、その電圧を保つ時間</summary>
    [JsonPropertyName("holdTime")]
    public double HoldTime { get; set; }

    /// <summary>前の形式のスルーレート（V/µs）。読み込みのときだけ使い、WaveformData.OnDeserialized で今の形式に直して消す（保存されない）</summary>
    [JsonPropertyName("slewRate"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? LegacySlewRate { get; set; }

    /// <summary>前の形式の長さ（ns。到達時間＋保持時間）。読み込みのときだけ使う（保存されない）</summary>
    [JsonPropertyName("duration"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? LegacyDuration { get; set; }

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>時間の単位の換算（ファイルは ns、画面は µs）</summary>
public static class TimeUnit
{
    /// <summary>ns → µs（画面に見せるとき）</summary>
    public static double NsToUs(double ns) => ns / 1000;

    /// <summary>µs → ns（画面の値をファイルに書くとき。小数の計算誤差は丸める）</summary>
    public static double UsToNs(double us) => Math.Round(us * 1000, 6);
}

/// <summary>デバイス名（機種名）から、中身のクラスと、設定できる値の範囲・刻み・初期値を決める。機種を増やしたらここに1行足す</summary>
public static class DeviceTypes
{
    /// <summary>
    /// デバイス名 → 中身の型、新しく作るときの作り方（初期の中身入り）、設定できる値の範囲・刻み・初期値（WaveformLimits）。
    /// 同じ中身の型（WaveformData など）でも、機種名ごとに違う範囲にできる。
    /// WaveformLimits は書いたプロパティだけ変わり、書かなかったものは WaveformLimits.cs の初期値になる。例：
    ///   ["PulseGen2"] = (typeof(WaveformData), l => WaveformData.CreateNew(l),
    ///                    new WaveformLimits { VoltageMin = 0, VoltageMax = 10, VoltageStep = 0.5, DefaultTargetVoltage = 3 }),
    /// </summary>
    private static readonly Dictionary<string, (Type Type, Func<WaveformLimits, DeviceData> CreateNew, WaveformLimits Limits)> Table = new()
    {
        ["PulseGen"] = (typeof(WaveformData), l => WaveformData.CreateNew(l), new WaveformLimits
        {
            VoltageMin = -14.3617,
            VoltageMax = 14.3617,
            VoltageStep = 1.43617,
            TimeStepUs = 0.05,
            RampTimeMinUs = 0.05,
            RampTimeMaxUs = 1000,
            HoldTimeMinUs = 0.05,
            HoldTimeMaxUs = 1000,
        }),
        // DC は時間だけ使う（信号の時間 = 保持時間の範囲・刻み、新しい信号の時間 = DefaultDcSignalTimeUs）
        ["DcSource"] = (typeof(DcSourceData), l => DcSourceData.CreateNew(l), new WaveformLimits
        {
            TimeStepUs = 0.05,
            HoldTimeMinUs = 0.05,
            HoldTimeMaxUs = 1000,
        }),
    };

    /// <summary>このデバイス名の、設定できる値の範囲・刻み・初期値（表にない名前なら WaveformLimits.Default）</summary>
    public static WaveformLimits LimitsFor(string deviceName) =>
        Table.TryGetValue(deviceName, out var entry) ? entry.Limits : WaveformLimits.Default;

    /// <summary>表にあるデバイス名（グラフペインの「追加 ▾」の一覧に出す）</summary>
    public static IReadOnlyCollection<string> Names => Table.Keys;

    /// <summary>このデバイス名の中身の型（表にない名前なら UnknownDeviceData＝中身をそのまま保持）</summary>
    public static Type For(string deviceName) =>
        Table.TryGetValue(deviceName, out var entry) ? entry.Type : typeof(UnknownDeviceData);

    /// <summary>
    /// このデバイス名用の中身を新しく作る（初期の中身入り：パルス1つ、信号1つ など）。新しく uuid を足すときは必ずこれで作る。
    /// JSON からの読み込みはこれを通らない（ファイルに無い中身が増えることはない）
    /// </summary>
    public static DeviceData Create(string deviceName) =>
        Table.TryGetValue(deviceName, out var entry) ? entry.CreateNew(entry.Limits) : new UnknownDeviceData();
}

/// <summary>
/// "waveforms" の中身（デバイス名 → uuid → 中身）を読み書きする。
/// 読むとき：デバイス名から型を決めて、その下の uuid の中身を全部その型で読む。uuid の文字列は Guid にする。
/// 書くとき：それぞれ実際の型で書く。uuid は Guid.ToString()（小文字・ハイフンあり）で書く。
/// </summary>
public class DeviceTableConverter : JsonConverter<Dictionary<string, Dictionary<Guid, DeviceData>>>
{
    public override Dictionary<string, Dictionary<Guid, DeviceData>> Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var result = new Dictionary<string, Dictionary<Guid, DeviceData>>();

        foreach (var device in doc.RootElement.EnumerateObject())      // デバイスごと
        {
            var type = DeviceTypes.For(device.Name);                   // ← デバイス名で型を決める
            var byUuid = new Dictionary<Guid, DeviceData>();

            foreach (var item in device.Value.EnumerateObject())       // uuid ごと
            {
                // GUID として読めないキーはエラーにする（捨てると、次の保存でそのデータが消えてしまうため。
                // 設定ファイルなら .bak を読むか、読み込み失敗のダイアログになる）
                if (!Guid.TryParse(item.Name, out var uuid))
                    throw new JsonException($"\"{device.Name}\" の中のキー \"{item.Name}\" が GUID の形ではありません。");

                byUuid[uuid] = (DeviceData?)item.Value.Deserialize(type, options)
                               ?? DeviceTypes.Create(device.Name);
            }

            result[device.Name] = byUuid;
        }
        return result;
    }

    public override void Write(Utf8JsonWriter writer,
        Dictionary<string, Dictionary<Guid, DeviceData>> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (device, byUuid) in value)
        {
            writer.WritePropertyName(device);
            writer.WriteStartObject();
            foreach (var (uuid, data) in byUuid)
            {
                writer.WritePropertyName(uuid.ToString());
                JsonSerializer.Serialize(writer, data, data.GetType(), options);   // 実際の型で書く
            }
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }
}
