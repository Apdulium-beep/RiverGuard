namespace RiverGuard.Core;

// Least squares in log space with B(Hб) fixed. Only measured elevations common
// to both profiles are admissible, including the outer edge of horizontal benches.
public sealed record ValleyShapeEstimate(double K, int Levels, double MaxDepth, double MaxErrorPercent)
{
    public static ValleyShapeEstimate Fit(RiverSection section)
    {
        double h0 = section.NormalDepth, z0 = section.Bed + h0;
        double width = section.LeftWidth + section.RightWidth;
        if (!double.IsFinite(z0) || !double.IsFinite(width) || h0 <= 0 ||
            section.LeftWidth <= 0 || section.RightWidth <= 0)
            throw new ArgumentException("Проверьте дно, бытовую глубину и ширины берегов.");

        BankPoint[] Profile(IEnumerable<BankPoint> bank, double start)
        {
            var points = bank.Prepend(new BankPoint { Distance = start, Elevation = z0 }).ToArray();
            for (int i = 1; i < points.Length; i++)
            {
                var point = points[i];
                if (!double.IsFinite(point.Distance) || !double.IsFinite(point.Elevation) ||
                    point.Distance <= points[i-1].Distance || point.Elevation < points[i-1].Elevation)
                    throw new ArgumentException("Расстояния должны возрастать, отметки не должны убывать от бытового уровня.");
            }
            return points;
        }

        static double At(BankPoint[] points, double z)
        {
            int i = Array.FindLastIndex(points, p => p.Elevation <= z);
            var low = points[i];
            if (low.Elevation == z) return low.Distance;
            var high = points[i+1];
            return low.Distance + (high.Distance-low.Distance) * ((z-low.Elevation)/(high.Elevation-low.Elevation));
        }

        var left = Profile(section.LeftBank, section.LeftWidth);
        var right = Profile(section.RightBank, section.RightWidth);
        double top = Math.Min(left[^1].Elevation, right[^1].Elevation);
        if (top <= z0) throw new ArgumentException("Нужна хотя бы одна горизонталь выше бытового уровня на каждом берегу.");
        var samples = left.Concat(right).Select(p => p.Elevation).Distinct()
            .Where(z => z > z0 && z <= top)
            .Select(z => (X: Math.Log((z-section.Bed)/h0), Y: Math.Log((At(left,z)+At(right,z))/width)))
            .ToArray();
        double k = samples.Sum(p => p.X*p.Y) / samples.Sum(p => p.X*p.X);
        double error = samples.Max(p => Math.Abs(Math.Exp(k*p.X-p.Y)-1)*100);
        if (!double.IsFinite(k) || k < 0 || k > 10 || !double.IsFinite(error))
            throw new ArgumentException("Оценка K вне диапазона 0–10. Проверьте профиль и единицы измерения.");
        return new(k, samples.Length, top-section.Bed, error);
    }
}
