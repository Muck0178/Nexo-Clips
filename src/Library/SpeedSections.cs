using System.Globalization;

namespace NexoClips;

internal readonly record struct SpeedSection(long Start, long End, int Percent)
{
    internal double Duration => (End - Start) * 100d / Percent;
    internal static string Number(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
    internal static string Seconds(double milliseconds) => Number(milliseconds / 1000d);

    internal static SpeedSection[] Plan(long start, long end, IEnumerable<SpeedSection> sections)
    {
        var plan = new List<SpeedSection>();
        long position = start;
        foreach (var part in sections.OrderBy(part => part.Start))
        {
            long from = Math.Max(part.Start, start), to = Math.Min(part.End, end);
            if (to <= from) continue;
            if (from < position || part.Percent is not (50 or 100 or 200))
                throw new ArgumentException(Local("Las secciones de velocidad no pueden superponerse.", "Speed sections cannot overlap."));
            if (from > position) plan.Add(new(position, from, 100));
            plan.Add(new(from, to, part.Percent));
            position = to;
        }
        if (position < end) plan.Add(new(position, end, 100));
        return plan.ToArray();
    }

    internal static long Retimed(long marker, IEnumerable<SpeedSection> plan)
    {
        double time = 0;
        foreach (var span in plan)
        {
            if (marker < span.End)
                return (long)Math.Round(time + (marker - span.Start) * 100d / span.Percent);
            time += span.Duration;
        }
        return (long)Math.Round(time);
    }
}
