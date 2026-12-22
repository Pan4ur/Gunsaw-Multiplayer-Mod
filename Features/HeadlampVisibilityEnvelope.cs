internal sealed class HeadlampVisibilityEnvelope
{
    internal readonly struct Span(double start, double end, double slope, double intercept, int segment = -1)
    {
        internal readonly double Start = start;
        internal readonly double End = end;
        internal readonly double Slope = slope;
        internal readonly double Intercept = intercept;
        internal readonly int Segment = segment;

        internal double At(double angle) => Slope * angle + Intercept;
    }

    private readonly List<Span> blockers = new();
    private readonly Stack<List<Span>> pool = new();
    private List<Span>? result;
    private double min;
    private double max;

    internal void Reset(double start, double end)
    {
        if (result != null)
        {
            Return(result);
            result = null;
        }
        blockers.Clear();
        min = start;
        max = end;
    }

    internal bool AddSegment(double ax, double ay, double bx, double by, int segment = -1)
    {
        var start = 0d;
        var end = 1d;
        if (!Clip(ax - min * ay, bx - min * by, ref start, ref end) ||
            !Clip(max * ay - ax, max * by - bx, ref start, ref end) ||
            !Clip(1d - ay, 1d - by, ref start, ref end))
            return false;

        var dx = bx - ax;
        var dy = by - ay;
        var cross = ax * by - ay * bx;
        if (cross == 0d)
            return false;

        var startY = ay + dy * start;
        var endY = ay + dy * end;
        if (startY <= 0d || endY <= 0d)
            return false;
        var u0 = (ax + dx * start) / startY;
        var u1 = (ax + dx * end) / endY;
        var left = Math.Max(min, Math.Min(u0, u1));
        var right = Math.Min(max, Math.Max(u0, u1));
        if (right <= left)
            return false;

        blockers.Add(new Span(left, right, dy / cross, -dx / cross, segment));
        return true;
    }

    internal List<Span> Calculate()
    {
        if (blockers.Count == 0)
        {
            result = Rent();
            result.Add(new Span(min, max, 0d, 1d));
        }
        else
        {
            result = Build(0, blockers.Count);
        }
        return result;
    }

    private static bool Clip(double a, double b, ref double start, ref double end)
    {
        if (a < 0d)
        {
            if (b < 0d)
                return false;
            start = Math.Max(start, a / (a - b));
        }
        else if (b < 0d)
        {
            end = Math.Min(end, a / (a - b));
        }
        return start < end;
    }

    private List<Span> Build(int start, int count)
    {
        if (count == 1)
        {
            var blocker = blockers[start];
            var spans = Rent();
            if (blocker.Start > min)
                spans.Add(new Span(min, blocker.Start, 0d, 1d));
            spans.Add(blocker);
            if (blocker.End < max)
                spans.Add(new Span(blocker.End, max, 0d, 1d));
            return spans;
        }

        var leftCount = count / 2;
        var left = Build(start, leftCount);
        var right = Build(start + leftCount, count - leftCount);
        var merged = Rent();
        var i = 0;
        var j = 0;
        while (i < left.Count && j < right.Count)
        {
            var a = left[i];
            var b = right[j];
            var lo = Math.Max(a.Start, b.Start);
            var hi = Math.Min(a.End, b.End);
            if (hi > lo)
                Merge(merged, a, b, lo, hi);
            if (a.End <= b.End)
                i++;
            if (b.End <= a.End)
                j++;
        }
        Return(left);
        Return(right);
        return merged;
    }

    private static void Merge(List<Span> output, Span a, Span b, double lo, double hi)
    {
        var low = a.At(lo) - b.At(lo);
        var high = a.At(hi) - b.At(hi);
        if (low >= 0d && high >= 0d)
            Append(output, a, lo, hi);
        else if (low <= 0d && high <= 0d)
            Append(output, b, lo, hi);
        else
        {
            var crossing = Math.Max(lo, Math.Min(hi, lo + (hi - lo) * low / (low - high)));
            Append(output, low > 0d ? a : b, lo, crossing);
            Append(output, high > 0d ? a : b, crossing, hi);
        }
    }

    private static void Append(List<Span> output, Span span, double start, double end)
    {
        if (end <= start)
            return;
        if (output.Count != 0)
        {
            var previous = output[output.Count - 1];
            if (previous.End == start && previous.Slope == span.Slope && previous.Intercept == span.Intercept && previous.Segment == span.Segment)
            {
                output[output.Count - 1] = new Span(previous.Start, end, span.Slope, span.Intercept, span.Segment);
                return;
            }
        }
        output.Add(new Span(start, end, span.Slope, span.Intercept, span.Segment));
    }

    private List<Span> Rent() => pool.Count == 0 ? new List<Span>(4) : pool.Pop();

    private void Return(List<Span> spans)
    {
        spans.Clear();
        pool.Push(spans);
    }
}