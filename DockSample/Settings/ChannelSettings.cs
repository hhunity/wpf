using System.ComponentModel;

namespace DockSample.Settings;

/// <summary>
/// 測定のチャンネル。決まった値しか入らないキーは、string ではなく enum にする（取り違え・打ち間違いをコンパイルで防ぐため）。
/// JSON には名前（"Ch1"）で保存されるので、名前を変えると前の設定が読めなくなる。表示名を変えたいときは [Description] だけ変える
/// </summary>
public enum Channel
{
    [Description("Channel 1")]
    Ch1,

    [Description("Channel 2")]
    Ch2,

    [Description("Channel 3")]
    Ch3,

    [Description("Channel 4")]
    Ch4,
}

/// <summary>
/// チャンネルごとの設定（AppSettings.Channels の値）。
/// JSON では "Ch1": { "Enabled": true, "Gain": 1.0 } のように、enum の名前をキーにして並ぶ
/// </summary>
public class ChannelSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>倍率</summary>
    public double Gain { get; set; } = 1.0;
}
