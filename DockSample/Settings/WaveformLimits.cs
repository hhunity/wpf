namespace DockSample.Settings;

/// <summary>
/// 波形で設定できる値の範囲と刻み。範囲・刻みを変えるときは、ここの初期値を書き換える（App.xaml.cs で DI に1つだけ登録）。
///
/// ・電圧（目標電圧・初期電圧）：VoltageMin 〜 VoltageMax、VoltageStep 刻み（0 V からの倍数）
/// ・時間（セグメント・DC の信号の長さ。µs）：TimeMinUs 〜 TimeMaxUs、TimeStepUs 刻み
/// ・傾き（スルーレート。V/µs）：電圧と時間の刻みから決まる
///     刻み = VoltageStep / TimeStepUs（時間1刻みで電圧が1刻み変わる傾き）
///     最小 = 刻みと同じ（いちばんゆっくり。0 にはしない）
///     最大 = (VoltageMax − VoltageMin) / TimeStepUs（最小から最大まで、時間1刻みで変わる傾き）
///
/// 入力された値・グラフで動かした値は、書き込むたびに刻みに丸めて範囲に収める（WaveformSeriesConverter.Normalize）。
/// VoltageMin / VoltageMax は VoltageStep の倍数にしておくこと（倍数でないと、端の値だけ刻みからずれる）。
/// TimeMinUs は TimeStepUs 以上にしておくこと（グラフの点が重ならないように、点と点の間を1刻み以上空けるため）。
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

    /// <summary>傾きの刻み（V/µs）：時間1刻みで電圧が1刻み変わる傾き</summary>
    public double SlewRateStep => VoltageStep / TimeStepUs;

    /// <summary>傾きの最小（V/µs）：刻みと同じ</summary>
    public double SlewRateMin => SlewRateStep;

    /// <summary>傾きの最大（V/µs）：最小の電圧から最大の電圧まで、時間1刻みで変わる傾き</summary>
    public double SlewRateMax => (VoltageMax - VoltageMin) / TimeStepUs;

    /// <summary>画面に出す説明（編集欄の上に表示）</summary>
    public string Summary =>
        $"電圧 {VoltageMin:0.#####}〜{VoltageMax:0.#####} V（{VoltageStep:0.#####} V 刻み）　" +
        $"時間 {TimeMinUs:0.###}〜{TimeMaxUs:0.###} µs（{TimeStepUs:0.###} µs 刻み）　" +
        $"スルーレート {SlewRateMin:0.####}〜{SlewRateMax:0.####} V/µs（{SlewRateStep:0.####} 刻み）";

    /// <summary>電圧を刻みに丸めて範囲に収める</summary>
    public double SnapVoltage(double volt) => Snap(volt, VoltageStep, VoltageMin, VoltageMax);

    /// <summary>時間（µs）を刻みに丸めて範囲に収める</summary>
    public double SnapTimeUs(double us) => Snap(us, TimeStepUs, TimeMinUs, TimeMaxUs);

    /// <summary>傾き（V/µs）を刻みに丸めて範囲に収める</summary>
    public double SnapSlewRate(double rate) => Snap(rate, SlewRateStep, SlewRateMin, SlewRateMax);

    /// <summary>step の倍数に丸めて min 〜 max に収める（丸めで出る 0.30000000000000004 のような誤差も消す）</summary>
    public static double Snap(double value, double step, double min, double max) =>
        Math.Min(max, Math.Max(min, Math.Round(Math.Round(value / step) * step, 10)));
}
