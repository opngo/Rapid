namespace Rapid.Core;

/// <summary>Loss-bounded visualization of actual verified-piece positions.</summary>
public static class PieceMapBins
{
    public static double[] Aggregate(IReadOnlyList<bool> pieces, int maximumBins)
    {
        if (maximumBins < 1) throw new ArgumentOutOfRangeException(nameof(maximumBins));
        if (pieces.Count == 0) return [];
        var count = Math.Min(pieces.Count, maximumBins);
        var result = new double[count];
        for (var bin = 0; bin < count; bin++) {
            var start = (int)((long)bin * pieces.Count / count);
            var end = (int)((long)(bin + 1) * pieces.Count / count);
            var verified = 0;
            for (var i = start; i < end; i++) if (pieces[i]) verified++;
            result[bin] = (double)verified / (end - start);
        }
        return result;
    }
}
