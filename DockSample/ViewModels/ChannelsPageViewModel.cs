using CommunityToolkit.Mvvm.ComponentModel;
using DockSample.Services;
using DockSample.Settings;

namespace DockSample.ViewModels;

/// <summary>
/// 設定 → チャンネル。enum（Channel）をキーにした辞書（AppSettings.Channels）を、画面の行に対応付ける例
/// </summary>
public class ChannelsPageViewModel : SettingsPageViewModel
{
    public ChannelsPageViewModel(ISettingsService settings) : base("Channels", settings)
    {
        // 行は enum の値から1回だけ作る（チャンネルは増減しないので、読み直しのときは中の値だけ入れ替える）
        Rows = Enum.GetValues<Channel>().Select(c => new ChannelRowViewModel(c, Write)).ToList();
        Load();
    }

    /// <summary>チャンネルごとの行（enum に書いた順）</summary>
    public IReadOnlyList<ChannelRowViewModel> Rows { get; }

    protected override object GetSection(AppSettings s) => s.Channels;

    protected override void LoadFrom(AppSettings s)
    {
        foreach (var row in Rows)
        {
            // 辞書にないチャンネル（一度も変えていない）は、初期値で表示する
            row.LoadFrom(s.Channels.GetValueOrDefault(row.Channel) ?? new ChannelSettings());
        }
    }
}

/// <summary>チャンネル1つ分の行</summary>
public partial class ChannelRowViewModel : ObservableObject
{
    private readonly Action<string, Action<AppSettings>> _write;

    // LoadFrom で値を入れている間は、設定に書き戻さない。
    // 書き戻すと、辞書になかったチャンネルが初期値で足されて、変えていないのに「未保存の変更あり」になるため
    private bool _loading;

    /// <param name="channel">この行のチャンネル（辞書のキー）</param>
    /// <param name="write">ページの Write（Undo・タブの ● の仕組みに乗せるため、ページを通して書く）</param>
    public ChannelRowViewModel(Channel channel, Action<string, Action<AppSettings>> write)
    {
        Channel = channel;
        _write = write;
    }

    /// <summary>辞書のキー。画面では App.xaml の DataTemplate が [Description] の名前で出す</summary>
    public Channel Channel { get; }

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial double Gain { get; set; }

    public void LoadFrom(ChannelSettings c)
    {
        _loading = true;
        try
        {
            Enabled = c.Enabled;
            Gain = c.Gain;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnEnabledChanged(bool value) => Write(nameof(Enabled), c => c.Enabled = value);
    partial void OnGainChanged(double value) => Write(nameof(Gain), c => c.Gain = value);

    // key は "Channels.Ch1.Gain" のように、辞書のキー（enum の名前）を入れる
    private void Write(string property, Action<ChannelSettings> change)
    {
        if (_loading) return;
        _write($"Channels.{Channel}.{property}", s =>
        {
            // 辞書にまだなければ、初期値で足してから変える
            if (!s.Channels.TryGetValue(Channel, out var c)) s.Channels[Channel] = c = new ChannelSettings();
            change(c);
        });
    }
}
