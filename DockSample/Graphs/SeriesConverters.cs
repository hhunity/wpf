using DockSample.Settings;

namespace DockSample.Graphs;

/// <summary>グラフの線1本（ScottPlot の型は使わない）</summary>
public record Series(string Name, double[] Xs, double[] Ys);

/// <summary>下の編集欄で選んでいるセグメント（グラフで目立たせる）。Pulse は何番目のパルス、Segment はその中の何番目か</summary>
public record SegmentSelection(int Pulse, int Segment);

/// <summary>DC の編集欄で選んでいる信号（グラフで目立たせる）。Index は何番目の信号か</summary>
public record SignalSelection(int Index);

/// <summary>
/// 1方向（X または Y）の動かし方：刻みと範囲。刻みは Origin から数えた倍数（Origin + n × Step）。Origin は省略すると 0
/// </summary>
public record AxisRule(double Step, double Min = double.MinValue, double Max = double.MaxValue, double Origin = 0)
{
    /// <summary>刻みに合わせて、範囲に収める（0.1 刻みの丸めで出る 0.30000000000000004 のような誤差も消す）</summary>
    public double Snap(double value) =>
        Math.Clamp(Math.Round(Origin + Math.Round((value - Origin) / Step) * Step, 10), Min, Max);
}

/// <summary>
/// グラフ上の動かせる点（ハンドル）。
/// Id はどのデータの点かを表す（機種ごとのクラスだけが意味を知っている）。XRule / YRule が null の方向には動かせない。
/// 両方 null なら動かせない点（印だけ付ける。グラフでは灰色の丸）。
/// </summary>
public record Handle(string Id, double X, double Y, AxisRule? XRule, AxisRule? YRule)
{
    /// <summary>どちらの方向にも動かせない点か</summary>
    public bool IsFixed => XRule is null && YRule is null;

    /// <summary>マウスの位置を、動かせる方向・刻み・範囲に合わせた位置にする（動かせない方向は元のまま）</summary>
    public (double X, double Y) Snap(double x, double y) =>
        (XRule?.Snap(x) ?? X, YRule?.Snap(y) ?? Y);
}

/// <summary>
/// 機種ごとのグラフの定義。機種ごとに1クラス作り、DI に ISeriesConverter として登録する。
/// ・データ → 線（Convert）
/// ・データ → 動かせる点（GetHandles）と、動かしたときのデータの書き換え方（Move）
/// グラフ側（GraphViewModel / GraphView）は Series と Handle だけを扱うので、機種が増えても変えなくてよい。
/// </summary>
public interface ISeriesConverter
{
    bool CanConvert(DeviceData data);
    IReadOnlyList<Series> Convert(DeviceData data);
    /// <summary>動かせる点。limits はその機種の値の範囲と刻み（DeviceTypes.LimitsFor）</summary>
    IReadOnlyList<Handle> GetHandles(DeviceData data, DeviceLimits limits);

    /// <summary>handle を (x, y) に動かした結果をデータに書き込む（x, y は Snap 済み）</summary>
    void Move(DeviceData data, Handle handle, double x, double y);

    /// <summary>選んでいるもの（SegmentSelection など）がグラフのどこかを、線（点付き）で返す。目立たせて描かれる</summary>
    IReadOnlyList<Series> GetHighlight(DeviceData data, object? selection);

    /// <summary>
    /// 書き換えたあとのデータを、その機種の決まりに合わせて直す（点が重ならないように最小の間隔を空ける など）。
    /// GraphViewModel が書き換えるたびに、同じ Undo 1回分の中で呼ぶ
    /// </summary>
    void Normalize(DeviceData data, DeviceLimits limits);
}

/// <summary>
/// 型の判定とキャストをまとめた基底。TData はデータの型、TLimits はその機種のリミットの型（DeviceTypes の表で組にしたもの）。
/// 派生クラスは型付きの版だけ書けばよい（動かせる点がない機種は Convert だけ）
/// </summary>
public abstract class SeriesConverter<TData, TLimits> : ISeriesConverter
    where TData : DeviceData where TLimits : DeviceLimits
{
    public bool CanConvert(DeviceData data) => data is TData;
    public IReadOnlyList<Series> Convert(DeviceData data) => Convert((TData)data);
    public IReadOnlyList<Handle> GetHandles(DeviceData data, DeviceLimits limits) => GetHandles((TData)data, (TLimits)limits);
    public void Move(DeviceData data, Handle handle, double x, double y) => Move((TData)data, handle, x, y);
    public IReadOnlyList<Series> GetHighlight(DeviceData data, object? selection) => GetHighlight((TData)data, selection);
    public void Normalize(DeviceData data, DeviceLimits limits) => Normalize((TData)data, (TLimits)limits);

    protected abstract IReadOnlyList<Series> Convert(TData data);
    protected virtual IReadOnlyList<Handle> GetHandles(TData data, TLimits limits) => Array.Empty<Handle>();
    protected virtual void Move(TData data, Handle handle, double x, double y) { }
    protected virtual IReadOnlyList<Series> GetHighlight(TData data, object? selection) => Array.Empty<Series>();
    protected virtual void Normalize(TData data, TLimits limits) { }
}

/// <summary>
/// パルスを持つ機種：パルスを順番につなげて、1本の波形にする。
/// 次のパルスは、前のパルスが終わった時刻・電圧から続ける。
///
/// セグメント1つ = 前の電圧から目標電圧まで「到達時間」かけて直線で変わり、「保持時間」の間その電圧を保つ。
/// グラフの時間は µs（ファイルの rampTime / holdTime は ns なので換算する）。時間 0 の電圧は restingVoltage。
/// 値の範囲と刻みは機種ごとの PulseLimits（目標電圧・到達時間・保持時間のそれぞれ。GetHandles / Normalize に渡される）。書き込むたびに Normalize で刻みに丸めて範囲に収める。
///
/// 動かせる点：最初の点 (0, restingVoltage) 以外の全部の点。横は時間の刻み、縦は電圧の刻みで動く。
/// ・到達の点（Id "k.ramp"。目標電圧に着いたところ）と、終わりの点（Id "k.end"）。k は全パルスを通したセグメントの通し番号
/// ・動かすのはその点だけ。ほかの点の位置が変わらないように、隣の時間を計算し直す
///     到達の点を横に動かす → そのセグメントの到達時間と保持時間（終わりの時刻はそのまま）
///     終わりの点を横に動かす → そのセグメントの保持時間と、次のセグメントの到達時間（次の到達の時刻はそのまま）
///   動かせる範囲は、計算し直す時間がどれも PulseLimits の範囲に収まるところまで
/// ・同じセグメントの「到達の点」と「終わりの点」は同じ電圧なので、縦に動かすと両方動く
/// </summary>
public class WaveformSeriesConverter : SeriesConverter<WaveformData, PulseLimits>
{
    /// <summary>
    /// セグメント1つ分の形（全パルスを通した時刻。単位は µs）。
    /// VStart（前の目標電圧）の Start から、RampEnd まで傾斜して VEnd（目標電圧）に着き、End まで保つ。
    /// </summary>
    private sealed record Shape(SegmentData Segment, double Start, double RampEnd, double End, double VStart, double VEnd);

    /// <summary>全パルスのセグメントを順に並べ、それぞれの形を計算する</summary>
    private static List<Shape> Layout(WaveformData data)
    {
        var list = new List<Shape>();
        double t = 0, v = data.RestingVoltage;   // 今の時刻と電圧（時間 0 は restingVoltage。パルスをまたいで引き継ぐ）
        foreach (var seg in data.Pulses.SelectMany(p => p.Segments))
        {
            var rampEnd = t + Math.Max(0, TimeUnit.NsToUs(seg.RampTime));
            var end = rampEnd + Math.Max(0, TimeUnit.NsToUs(seg.HoldTime));
            list.Add(new Shape(seg, t, rampEnd, end, v, seg.TargetVoltage));
            t = end;
            v = seg.TargetVoltage;
        }
        return list;
    }

    protected override IReadOnlyList<Series> Convert(WaveformData data)
    {
        var xs = new List<double> { 0 };
        var ys = new List<double> { data.RestingVoltage };
        foreach (var s in Layout(data))
        {
            xs.Add(s.RampEnd); ys.Add(s.VEnd);   // 到達
            xs.Add(s.End); ys.Add(s.VEnd);       // 保持の終わり
        }
        return new[] { new Series("波形", xs.ToArray(), ys.ToArray()) };
    }

    protected override IReadOnlyList<Handle> GetHandles(WaveformData data, PulseLimits limits)
    {
        var shapes = Layout(data);
        // 始まりの (0, restingVoltage)。グラフでは動かせない（値は編集欄の「初期電圧」で変える）
        var handles = new List<Handle> { new("start", 0, data.RestingVoltage, null, null) };
        // 電圧：最小から数えた刻み。上は最大を超えない一番上の刻み
        var y = new AxisRule(limits.VoltageStep, limits.VoltageMin, limits.VoltageTop, Origin: limits.VoltageMin);

        for (var k = 0; k < shapes.Count; k++)
        {
            var s = shapes[k];
            var next = k + 1 < shapes.Count ? shapes[k + 1] : null;

            // 到達の点：到達時間（x − Start）と保持時間（End − x）がどちらも範囲に収まるところ
            var rampMin = Math.Max(s.Start + limits.RampTimeMinUs, s.End - limits.HoldTimeMaxUs);
            var rampMax = Math.Min(s.Start + limits.RampTimeMaxUs, s.End - limits.HoldTimeMinUs);
            handles.Add(new Handle($"{k}.ramp", s.RampEnd, s.VEnd, XRule(limits, rampMin, rampMax, s.RampEnd), y));

            // 終わりの点：保持時間（x − RampEnd）と、次の到達時間（次の RampEnd − x）がどちらも範囲に収まるところ
            var endMin = s.RampEnd + limits.HoldTimeMinUs;
            var endMax = s.RampEnd + limits.HoldTimeMaxUs;
            if (next is not null)
            {
                endMin = Math.Max(endMin, next.RampEnd - limits.RampTimeMaxUs);
                endMax = Math.Min(endMax, next.RampEnd - limits.RampTimeMinUs);
            }
            handles.Add(new Handle($"{k}.end", s.End, s.VEnd, XRule(limits, endMin, endMax, s.End), y));
        }
        return handles;
    }

    protected override void Move(WaveformData data, Handle handle, double x, double y)
    {
        var shapes = Layout(data);
        var parts = handle.Id.Split('.');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var k) || k < 0 || k >= shapes.Count) return;

        var s = shapes[k];
        s.Segment.TargetVoltage = y;
        if (parts[1] == "ramp")
        {
            // 到達の時刻を x に。終わりの時刻はそのまま（そのぶん保持時間が伸び縮みする）
            s.Segment.RampTime = TimeUnit.UsToNs(x - s.Start);
            s.Segment.HoldTime = TimeUnit.UsToNs(s.End - x);
        }
        else
        {
            // 終わりの時刻を x に。次のセグメントの到達の時刻はそのまま（そのぶん次の到達時間が伸び縮みする）
            s.Segment.HoldTime = TimeUnit.UsToNs(x - s.RampEnd);
            if (k + 1 < shapes.Count)
                shapes[k + 1].Segment.RampTime = TimeUnit.UsToNs(shapes[k + 1].RampEnd - x);
        }
    }

    /// <summary>選んでいるセグメントの部分（始まり → 到達 → 終わり）</summary>
    protected override IReadOnlyList<Series> GetHighlight(WaveformData data, object? selection)
    {
        if (selection is not SegmentSelection sel || sel.Pulse >= data.Pulses.Count) return Array.Empty<Series>();

        // 全パルスを通した通し番号にする（Layout はパルスをまたいで並べているので）
        var k = data.Pulses.Take(sel.Pulse).Sum(p => p.Segments.Count) + sel.Segment;
        var shapes = Layout(data);
        if (sel.Segment >= data.Pulses[sel.Pulse].Segments.Count || k >= shapes.Count) return Array.Empty<Series>();

        var s = shapes[k];
        return new[]
        {
            new Series("選択中", new[] { s.Start, s.RampEnd, s.End }, new[] { s.VStart, s.VEnd, s.VEnd }),
        };
    }

    /// <summary>横方向の決まり。範囲が作れない（最小 &gt; 最大）ほど詰まっているときは、今の位置から動かさない</summary>
    private static AxisRule XRule(PulseLimits limits, double min, double max, double current) =>
        min <= max ? new AxisRule(limits.TimeStepUs, min, max) : new AxisRule(limits.TimeStepUs, current, current);

    /// <summary>
    /// 書き込むたびに呼ばれる。目標電圧・到達時間・保持時間を、それぞれ PulseLimits の刻みに丸めて範囲に収める（初期電圧も電圧の刻み・範囲）。
    /// 時間の最小が刻み以上なら、グラフの点が重なることもない
    /// </summary>
    protected override void Normalize(WaveformData data, PulseLimits limits)
    {
        data.RestingVoltage = limits.SnapVoltage(data.RestingVoltage);
        foreach (var seg in data.Pulses.SelectMany(p => p.Segments))
        {
            seg.TargetVoltage = limits.SnapVoltage(seg.TargetVoltage);
            seg.RampTime = TimeUnit.UsToNs(limits.SnapRampTimeUs(TimeUnit.NsToUs(seg.RampTime)));
            seg.HoldTime = TimeUnit.UsToNs(limits.SnapHoldTimeUs(TimeUnit.NsToUs(seg.HoldTime)));
        }
    }
}

/// <summary>
/// DC の機種：信号（Hi = 2V / Low = −2V / Zero = 0V）を順に並べた矩形波。時間の範囲と刻みは DcLimits。
/// 各信号はその電圧を duration の間保ち、次の信号との境目で垂直に切り替わる。時間は µs（ファイルの duration は ns）。
/// 今はグラフでは動かせない（点は印だけ。動かせない点として灰色の四角で出す）
/// </summary>
public class DcSourceSeriesConverter : SeriesConverter<DcSourceData, DcLimits>
{
    protected override IReadOnlyList<Series> Convert(DcSourceData data)
    {
        var points = Corners(data);
        if (points.Count == 0) return Array.Empty<Series>();
        return new[] { new Series("信号", points.Select(p => p.X).ToArray(), points.Select(p => p.Y).ToArray()) };
    }

    /// <summary>選んでいる信号の部分（始まり → 終わりの横線）</summary>
    protected override IReadOnlyList<Series> GetHighlight(DcSourceData data, object? selection)
    {
        if (selection is not SignalSelection sel) return Array.Empty<Series>();
        var points = Corners(data);   // 信号ごとに2点ずつ（始まり・終わり）
        var i = sel.Index * 2;
        if (i + 1 >= points.Count) return Array.Empty<Series>();
        return new[]
        {
            new Series("選択中", new[] { points[i].X, points[i + 1].X }, new[] { points[i].Y, points[i + 1].Y }),
        };
    }

    /// <summary>信号の時間を DcLimits の刻み・範囲に収める（最小があるので点も重ならない）</summary>
    protected override void Normalize(DcSourceData data, DcLimits limits)
    {
        foreach (var signal in data.Signals)
            signal.Duration = TimeUnit.UsToNs(limits.SnapDurationUs(TimeUnit.NsToUs(signal.Duration)));
    }

    /// <summary>角の点に印を付ける（動かせない点）</summary>
    protected override IReadOnlyList<Handle> GetHandles(DcSourceData data, DcLimits limits) =>
        Corners(data).Select((p, i) => new Handle($"corner{i}", p.X, p.Y, null, null)).ToList();

    /// <summary>矩形波の角の点：信号ごとに (始まり, 電圧) と (終わり, 電圧)</summary>
    private static List<(double X, double Y)> Corners(DcSourceData data)
    {
        var points = new List<(double X, double Y)>();
        double t = 0;
        foreach (var signal in data.Signals)
        {
            var v = DcLevel.ToVoltage(signal.Level);
            var end = t + Math.Max(0, TimeUnit.NsToUs(signal.Duration));
            points.Add((t, v));     // 始まり（前の信号の終わりと同じ時刻なので、そこで垂直に切り替わる）
            points.Add((end, v));   // 終わり
            t = end;
        }
        return points;
    }
}
