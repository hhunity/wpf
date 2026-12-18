namespace DockSample.Settings;

/// <summary>
/// 波形で設定できる値の範囲と刻みと、新しく作るときの初期値。変えるときは、ここのプロパティの値を書き換える。
/// 使うのは Current の1つだけ（DI にも同じものを登録している。データクラスの CreateNew は DI を通らないので Current を見る）。
///
/// セグメントの3つの値それぞれにかかる：
/// ・目標電圧（と初期電圧）：VoltageMin 〜 VoltageMax、VoltageStep 刻み（0 V からの倍数）
/// ・到達時間（目標電圧まで変わるのにかける時間。µs）：RampTimeMinUs 〜 RampTimeMaxUs、TimeStepUs 刻み
/// ・保持時間（目標電圧を保つ時間。µs）：HoldTimeMinUs 〜 HoldTimeMaxUs、TimeStepUs 刻み。DC の信号の時間もこれ
///
/// 入力された値・グラフで動かした値は、書き込むたびに刻みに丸めて範囲に収める（WaveformSeriesConverter.Normalize）。
/// 最小・最大はそれぞれの刻みの倍数にしておくこと（倍数でないと、端の値だけ刻みからずれる）。
/// 時間の最小は TimeStepUs 以上にしておくこと（0 だとグラフの点が重なり、つまんで動かせなくなる）。
///
/// 新しく作るとき（波形・パルス・セグメント・DC の信号を追加したとき）の初期値は Default～。
/// 使うときに刻みに丸めて範囲に収めるので、範囲や刻みを変えても初期値が範囲の外になることはない。
/// </summary>
public class WaveformLimits
{
    /// <summary>アプリで使う1つ（DI にもこれを登録する）</summary>
    public static WaveformLimits Current { get; } = new();

    // ===== 新しく作るときの初期値 =====
    // 好きな数字を書いてよい（刻みに乗っていなくても、範囲の外でもよい）。
    // 使うときに、それぞれの刻みのいちばん近い値に丸めて範囲に収める（例：電圧 5 → 4.30851、到達時間 0.12 → 0.1）

    /// <summary>新しい波形の初期電圧（V）</summary>
    public double DefaultRestingVoltage { get; init; } = 0;

    /// <summary>新しいセグメントの目標電圧（V）。使うときは電圧の刻みに丸める（5 → 4.30851）</summary>
    public double DefaultTargetVoltage { get; init; } = 5;

    /// <summary>新しいセグメントの到達時間（µs）</summary>
    public double DefaultRampTimeUs { get; init; } = 1;

    /// <summary>新しいセグメントの保持時間（µs）</summary>
    public double DefaultHoldTimeUs { get; init; } = 10;

    /// <summary>新しい DC の信号の時間（µs。保持時間の刻み・範囲に合わせる）</summary>
    public double DefaultDcSignalTimeUs { get; init; } = 10;

    // ===== 範囲と刻み =====

    /// <summary>電圧の最小（V）。仮の値：−10 刻み</summary>
    public double VoltageMin { get; init; } = -14.3617;

    /// <summary>電圧の最大（V）。仮の値：＋10 刻み</summary>
    public double VoltageMax { get; init; } = 14.3617;

    /// <summary>電圧の刻み（V）</summary>
    public double VoltageStep { get; init; } = 1.43617;

    /// <summary>時間の刻み（µs）。到達時間・保持時間の両方</summary>
    public double TimeStepUs { get; init; } = 0.05;

    /// <summary>到達時間の最小（µs）。仮の値</summary>
    public double RampTimeMinUs { get; init; } = 0.05;

    /// <summary>到達時間の最大（µs）。仮の値</summary>
    public double RampTimeMaxUs { get; init; } = 1000;

    /// <summary>保持時間の最小（µs）。仮の値</summary>
    public double HoldTimeMinUs { get; init; } = 0.05;

    /// <summary>保持時間の最大（µs）。仮の値</summary>
    public double HoldTimeMaxUs { get; init; } = 1000;

    /// <summary>画面に出す説明（編集欄の上に表示）</summary>
    public string Summary =>
        $"電圧 {VoltageMin:0.#####}〜{VoltageMax:0.#####} V（{VoltageStep:0.#####} V 刻み）　" +
        $"到達時間 {RampTimeMinUs:0.###}〜{RampTimeMaxUs:0.###} µs　" +
        $"保持時間 {HoldTimeMinUs:0.###}〜{HoldTimeMaxUs:0.###} µs（時間は {TimeStepUs:0.###} µs 刻み）";

    /// <summary>電圧を刻みに丸めて範囲に収める</summary>
    public double SnapVoltage(double volt) => Snap(volt, VoltageStep, VoltageMin, VoltageMax);

    /// <summary>到達時間（µs）を刻みに丸めて範囲に収める</summary>
    public double SnapRampTimeUs(double us) => Snap(us, TimeStepUs, RampTimeMinUs, RampTimeMaxUs);

    /// <summary>保持時間（µs）を刻みに丸めて範囲に収める</summary>
    public double SnapHoldTimeUs(double us) => Snap(us, TimeStepUs, HoldTimeMinUs, HoldTimeMaxUs);

    /// <summary>step の倍数に丸めて min 〜 max に収める（丸めで出る 0.30000000000000004 のような誤差も消す）</summary>
    public static double Snap(double value, double step, double min, double max) =>
        Math.Min(max, Math.Max(min, Math.Round(Math.Round(value / step) * step, 10)));
}
