namespace DockSample.Settings;

/// <summary>
/// 波形で設定できる値の範囲と刻み。範囲・刻みを変えるときは、ここの初期値を書き換える（App.xaml.cs で DI に1つだけ登録）。
///
/// デバイスに渡るのは電圧と時間なので、この2つの刻みを優先する。スルーレートは入力しやすさのためだけの値。
/// ・電圧（目標電圧・初期電圧）：VoltageMin 〜 VoltageMax、VoltageStep 刻み（0 V からの倍数）
/// ・時間（µs）：TimeMinUs 〜 TimeMaxUs、TimeStepUs 刻み。次の2つのそれぞれにかかる
///     到達時間（目標電圧に行くまでの時間 = 電圧の差 ÷ スルーレート）。上限は RampTimeMaxUs（保持を1刻み残すため）
///     長さ（セグメント・DC の信号の duration。到達時間込み）
/// ・スルーレート（V/µs）：刻みはない。入力されたら、そこから到達時間を出して時間の刻みに丸め、
///     「電圧の差 ÷ 丸めた到達時間」に直す（なので 28.7234 のような半端な値になることがある）
///
/// 入力された値・グラフで動かした値は、書き込むたびに刻みに丸めて範囲に収める（WaveformSeriesConverter.Normalize）。
/// VoltageMin / VoltageMax は VoltageStep の、TimeMinUs / TimeMaxUs は TimeStepUs の倍数にしておくこと
/// （倍数でないと、端の値だけ刻みからずれる）。TimeMinUs は TimeStepUs 以上にしておくこと（グラフの点が重ならないように）。
/// </summary>
public class WaveformLimits
{
    /// <summary>電圧の最小（V）。仮の値：−10 刻み</summary>
    public double VoltageMin { get; init; } = -14.3617;

    /// <summary>電圧の最大（V）。仮の値：＋10 刻み</summary>
    public double VoltageMax { get; init; } = 14.3617;

    /// <summary>電圧の刻み（V）</summary>
    public double VoltageStep { get; init; } = 1.43617;

    /// <summary>時間の最小（µs）。仮の値</summary>
    public double TimeMinUs { get; init; } = 0.05;

    /// <summary>時間の最大（µs）。仮の値</summary>
    public double TimeMaxUs { get; init; } = 1000;

    /// <summary>時間の刻み（µs）</summary>
    public double TimeStepUs { get; init; } = 0.05;

    /// <summary>到達時間（目標電圧に行くまでの時間）の上限（µs）。長さの中に保持を1刻み残せるように、時間の最大 − 1刻み</summary>
    public double RampTimeMaxUs => Math.Max(TimeMinUs, TimeMaxUs - TimeStepUs);

    /// <summary>スルーレートの最小（V/µs。目安）：電圧1刻みを到達時間の上限で変わる傾き</summary>
    public double SlewRateMin => VoltageStep / RampTimeMaxUs;

    /// <summary>スルーレートの最大（V/µs。目安）：電圧の最小から最大まで、時間の最小で変わる傾き</summary>
    public double SlewRateMax => (VoltageMax - VoltageMin) / TimeMinUs;

    /// <summary>画面に出す説明（編集欄の上に表示）</summary>
    public string Summary =>
        $"電圧 {VoltageMin:0.#####}〜{VoltageMax:0.#####} V（{VoltageStep:0.#####} V 刻み）　" +
        $"時間（到達時間・長さ） {TimeMinUs:0.###}〜{TimeMaxUs:0.###} µs（{TimeStepUs:0.###} µs 刻み）　" +
        "スルーレートは到達時間が刻みに乗るように直す";

    /// <summary>電圧を刻みに丸めて範囲に収める</summary>
    public double SnapVoltage(double volt) => Snap(volt, VoltageStep, VoltageMin, VoltageMax);

    /// <summary>時間（µs）を刻みに丸めて範囲に収める</summary>
    public double SnapTimeUs(double us) => Snap(us, TimeStepUs, TimeMinUs, TimeMaxUs);

    /// <summary>到達時間（µs）を時間の刻みに丸めて、時間の最小 〜 RampTimeMaxUs に収める</summary>
    public double SnapRampTimeUs(double us) => Snap(us, TimeStepUs, TimeMinUs, RampTimeMaxUs);

    /// <summary>step の倍数に丸めて min 〜 max に収める（丸めで出る 0.30000000000000004 のような誤差も消す）</summary>
    public static double Snap(double value, double step, double min, double max) =>
        Math.Min(max, Math.Max(min, Math.Round(Math.Round(value / step) * step, 10)));
}
