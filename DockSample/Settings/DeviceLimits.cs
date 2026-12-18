namespace DockSample.Settings;

/// <summary>
/// 機種ごとの「設定できる値の範囲と刻み・新しく作るときの初期値」の親。
/// 中身はデータの形（パラメータの種類）ごとに違うので、形ごとに派生クラスを作る（パルスを持つ機種は PulseLimits、DC は DcLimits）。
/// 機種ごとの値は DeviceTypes の表（Settings/WaveformSettings.cs）に new PulseLimits { VoltageStep = ..., ... } のように書く。
/// 書かなかったプロパティは、派生クラスに書いてある初期値になる。使う側は DeviceTypes.LimitsFor(機種名) で引き、自分の型にキャストして使う。
///
/// 新しく作るときの初期値（Default～）は好きな数字を書いてよい（刻みに乗っていなくても、範囲の外でもよい）。
/// 使うときに、それぞれの刻みのいちばん近い値に丸めて範囲に収める。
/// 入力された値・グラフで動かした値も、書き込むたびに刻みに丸めて範囲に収める（機種ごとの変換クラスの Normalize）。
///
/// 時間の単位：保存するデータと同じ ns（整数）で書く（～Ns）。画面（表・グラフ）は µs で見せるので、µs の値（～Us）は ns から計算して出す。
/// </summary>
public abstract class DeviceLimits
{
    /// <summary>step の倍数（0 から数える）に丸めて min 〜 max に収める。時間（ns の整数）用。整数どうしの計算なので誤差は出ない</summary>
    public static long SnapNs(long value, long step, long min, long max) =>
        Math.Clamp((long)Math.Round((double)value / step, MidpointRounding.AwayFromZero) * step, min, max);

    /// <summary>
    /// min から数えた step の倍数（min + n × step）のうち、いちばん近いものにする。
    /// n は 0 〜 (max − min) ÷ step の切り捨て までなので、max が刻みに乗っていなくても、結果はいつも刻みの上
    /// </summary>
    public static double SnapFromMin(double value, double step, double min, double max)
    {
        var top = Math.Floor((max - min) / step + 1e-9);
        var n = Math.Clamp(Math.Round((value - min) / step), 0, Math.Max(0, top));
        return Math.Round(min + n * step, 10);
    }
}

/// <summary>
/// パルスを持つ機種（WaveformData）のリミット。セグメントの3つの値それぞれにかかる：
/// ・目標電圧（と初期電圧）：VoltageMin 〜 VoltageMax、VoltageStep 刻み（VoltageMin から数えた倍数：VoltageMin + n × VoltageStep）。
///   VoltageMax が刻みに乗っていなければ、それを超えない一番上の刻み（VoltageTop）までになる
/// ・到達時間（目標電圧まで変わるのにかける時間。ns）：RampTimeMinNs 〜 RampTimeMaxNs、TimeStepNs 刻み
/// ・保持時間（目標電圧を保つ時間。ns）：HoldTimeMinNs 〜 HoldTimeMaxNs、TimeStepNs 刻み
/// 時間の最小・最大は時間の刻みの倍数にしておくこと（時間は 0 から数えた倍数なので、倍数でないと端の値だけ刻みからずれる）。
/// 時間の最小は TimeStepNs 以上にしておくこと（0 だとグラフの点が重なり、つまんで動かせなくなる）。
/// </summary>
public class PulseLimits : DeviceLimits
{
    /// <summary>ここに書いてある初期値のまま（編集欄が、合わない型のリミットを渡されたときの予備）</summary>
    public static PulseLimits Default { get; } = new();

    // ===== 新しく作るときの初期値 =====
    // 好きな数字を書いてよい（刻みに乗っていなくても、範囲の外でもよい）。
    // 使うときに、それぞれの刻みのいちばん近い値に丸めて範囲に収める（例：電圧 5 → 4.30851、到達時間 0.12 → 0.1）

    /// <summary>新しい波形の初期電圧（V）</summary>
    public double DefaultRestingVoltage { get; init; } = 0;

    /// <summary>新しいセグメントの目標電圧（V）。使うときは電圧の刻みに丸める（5 → 4.30851）</summary>
    public double DefaultTargetVoltage { get; init; } = 5;

    /// <summary>新しいセグメントの到達時間（ns）。1µs</summary>
    public long DefaultRampTimeNs { get; init; } = 1_000;

    /// <summary>新しいセグメントの保持時間（ns）。10µs</summary>
    public long DefaultHoldTimeNs { get; init; } = 10_000;

    // ===== 範囲と刻み =====

    /// <summary>電圧の最小（V）。仮の値：−10 刻み</summary>
    public double VoltageMin { get; init; } = -14.3617;

    /// <summary>電圧の最大（V）。仮の値：＋10 刻み</summary>
    public double VoltageMax { get; init; } = 14.3617;

    /// <summary>電圧の刻み（V）</summary>
    public double VoltageStep { get; init; } = 1.43617;

    /// <summary>時間の刻み（ns）。到達時間・保持時間の両方。50ns = 0.05µs</summary>
    public long TimeStepNs { get; init; } = 50;

    /// <summary>到達時間の最小（ns）。仮の値：50ns</summary>
    public long RampTimeMinNs { get; init; } = 50;

    /// <summary>到達時間の最大（ns）。仮の値：1ms</summary>
    public long RampTimeMaxNs { get; init; } = 1_000_000;

    /// <summary>保持時間の最小（ns）。仮の値：50ns</summary>
    public long HoldTimeMinNs { get; init; } = 50;

    /// <summary>保持時間の最大（ns）。仮の値：1ms</summary>
    public long HoldTimeMaxNs { get; init; } = 1_000_000;

    // 画面（表のホイール・グラフのドラッグ・説明）用の µs の値。ns から計算する
    public double TimeStepUs => TimeUnit.NsToUs(TimeStepNs);
    public double RampTimeMinUs => TimeUnit.NsToUs(RampTimeMinNs);
    public double RampTimeMaxUs => TimeUnit.NsToUs(RampTimeMaxNs);
    public double HoldTimeMinUs => TimeUnit.NsToUs(HoldTimeMinNs);
    public double HoldTimeMaxUs => TimeUnit.NsToUs(HoldTimeMaxNs);

    /// <summary>画面に出す説明（編集欄の上に表示）</summary>
    public string Summary =>
        $"電圧 {VoltageMin:0.#####}〜{VoltageTop:0.#####} V（{VoltageMin:0.#####} から {VoltageStep:0.#####} V 刻み）　" +
        $"到達時間 {RampTimeMinUs:0.###}〜{RampTimeMaxUs:0.###} µs　" +
        $"保持時間 {HoldTimeMinUs:0.###}〜{HoldTimeMaxUs:0.###} µs（時間は {TimeStepUs:0.###} µs 刻み）";

    /// <summary>電圧を刻みに丸めて範囲に収める</summary>
    public double SnapVoltage(double volt) => SnapFromMin(volt, VoltageStep, VoltageMin, VoltageMax);

    /// <summary>到達時間（ns）を刻みに丸めて範囲に収める</summary>
    public long SnapRampTime(long ns) => SnapNs(ns, TimeStepNs, RampTimeMinNs, RampTimeMaxNs);

    /// <summary>保持時間（ns）を刻みに丸めて範囲に収める</summary>
    public long SnapHoldTime(long ns) => SnapNs(ns, TimeStepNs, HoldTimeMinNs, HoldTimeMaxNs);

    /// <summary>電圧の最大として実際に使える値（VoltageMin から数えた刻みで、VoltageMax を超えない一番上）</summary>
    public double VoltageTop => SnapFromMin(VoltageMax, VoltageStep, VoltageMin, VoltageMax);
}

/// <summary>
/// DC の機種（DcSourceData）のリミット：信号の時間（ns）だけ。DurationMinNs 〜 DurationMaxNs、DurationStepNs 刻み（0 から数えた倍数）。
/// 最小は刻み以上にしておくこと（0 だとグラフの点が重なる）
/// </summary>
public class DcLimits : DeviceLimits
{
    /// <summary>ここに書いてある初期値のまま（編集欄が、合わない型のリミットを渡されたときの予備）</summary>
    public static DcLimits Default { get; } = new();

    /// <summary>新しい信号の時間（ns）。好きな数字でよい（使うときに刻み・範囲に合わせる）。10µs</summary>
    public long DefaultDurationNs { get; init; } = 10_000;

    /// <summary>信号の時間の最小（ns）。仮の値：50ns</summary>
    public long DurationMinNs { get; init; } = 50;

    /// <summary>信号の時間の最大（ns）。仮の値：1ms</summary>
    public long DurationMaxNs { get; init; } = 1_000_000;

    /// <summary>信号の時間の刻み（ns）。50ns = 0.05µs</summary>
    public long DurationStepNs { get; init; } = 50;

    // 画面（表のホイール）用の µs の値。ns から計算する
    public double DurationMinUs => TimeUnit.NsToUs(DurationMinNs);
    public double DurationMaxUs => TimeUnit.NsToUs(DurationMaxNs);
    public double DurationStepUs => TimeUnit.NsToUs(DurationStepNs);

    /// <summary>信号の時間（ns）を刻みに丸めて範囲に収める</summary>
    public long SnapDuration(long ns) => SnapNs(ns, DurationStepNs, DurationMinNs, DurationMaxNs);
}
