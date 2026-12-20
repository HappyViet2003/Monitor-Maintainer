namespace MonitorMaintainer.Core.Profiles;

/// <summary>A monitor rectangle on the virtual desktop.</summary>
public readonly record struct LayoutRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Overlaps(LayoutRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>True when the rectangles share at least an edge or a corner.</summary>
    public bool Touches(LayoutRect other) => X <= other.Right && other.X <= Right && Y <= other.Bottom && other.Y <= Bottom;
}

/// <summary>Arrangement rules for the profile editor.</summary>
public static class ProfileLayout
{
    /// <summary>Moves <paramref name="moving"/> so its edges line up with nearby edges of the others.</summary>
    public static LayoutRect Snap(LayoutRect moving, IEnumerable<LayoutRect> others, int threshold)
    {
        ArgumentNullException.ThrowIfNull(others);
        var list = others.ToList();
        var dx = Closest(list.SelectMany(o => new[] { o.X - moving.X, o.Right - moving.X, o.X - moving.Right, o.Right - moving.Right }), threshold);
        var dy = Closest(list.SelectMany(o => new[] { o.Y - moving.Y, o.Bottom - moving.Y, o.Y - moving.Bottom, o.Bottom - moving.Bottom }), threshold);
        return moving with { X = moving.X + dx, Y = moving.Y + dy };
    }

    /// <summary>Places the monitors side by side from left to right, top-aligned.</summary>
    public static IReadOnlyList<LayoutRect> ArrangeInRow(IReadOnlyList<LayoutRect> rects)
    {
        ArgumentNullException.ThrowIfNull(rects);
        var x = 0;
        var result = new List<LayoutRect>(rects.Count);
        foreach (var rect in rects)
        {
            result.Add(rect with { X = x, Y = 0 });
            x += rect.Width;
        }

        return result;
    }

    /// <summary>Problems Windows would reject or silently "fix": overlapping or detached monitors.</summary>
    public static IReadOnlyList<string> Validate(IReadOnlyList<(string Name, LayoutRect Rect)> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        var problems = new List<string>();
        for (var i = 0; i < monitors.Count; i++)
        {
            for (var j = i + 1; j < monitors.Count; j++)
            {
                if (monitors[i].Rect.Overlaps(monitors[j].Rect))
                {
                    problems.Add($"„{monitors[i].Name}“ und „{monitors[j].Name}“ überlappen sich.");
                }
            }
        }

        if (monitors.Count > 1 && problems.Count == 0)
        {
            var reached = new HashSet<int> { 0 };
            var queue = new Queue<int>([0]);
            while (queue.TryDequeue(out var current))
            {
                for (var k = 0; k < monitors.Count; k++)
                {
                    if (!reached.Contains(k) && monitors[current].Rect.Touches(monitors[k].Rect))
                    {
                        reached.Add(k);
                        queue.Enqueue(k);
                    }
                }
            }

            problems.AddRange(monitors.Where((_, k) => !reached.Contains(k)).Select(m => $"„{m.Name}“ berührt keinen anderen Bildschirm."));
        }

        return problems;
    }

    private static int Closest(IEnumerable<int> deltas, int threshold)
    {
        var best = 0;
        var found = false;
        foreach (var delta in deltas)
        {
            if (Math.Abs(delta) <= threshold && (!found || Math.Abs(delta) < Math.Abs(best)))
            {
                best = delta;
                found = true;
            }
        }

        return best;
    }
}
