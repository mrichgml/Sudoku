namespace Sudoku.Engine.Generation;

/// <summary>Makes the irregular regions of a Jigsaw puzzle.</summary>
internal static class RegionMaker
{
    /// <summary>Starts from square boxes and trades cells between neighbours, keeping every region in one piece.</summary>
    public static int[] Make(StableRandom random)
    {
        const int Size = 9, Trades = 60;
        var region = Enumerable.Range(0, Size * Size).Select(c => c / Size / 3 * 3 + c % Size / 3).ToArray();
        for (var done = 0; done < Trades;)
        {
            var a = random.Next(region.Length);
            var b = random.Next(region.Length);
            int from = region[a], to = region[b];
            if (from == to || !Touches(region, a, to) || !Touches(region, b, from))
                continue;
            (region[a], region[b]) = (to, from);
            if (IsConnected(region, from) && IsConnected(region, to))
                done++;
            else
                (region[a], region[b]) = (from, to);
        }
        return region;
    }

    /// <summary>Whether all the cells of a region join edge to edge.</summary>
    public static bool IsConnected(IReadOnlyList<int> region, int number)
    {
        var size = (int)Math.Sqrt(region.Count);
        var total = region.Count(r => r == number);
        if (total == 0)
            return false;
        var start = 0;
        while (region[start] != number)
            start++;
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>(seen);
        while (queue.TryDequeue(out var cell))
            foreach (var next in Neighbours(cell, size))
                if (region[next] == number && seen.Add(next))
                    queue.Enqueue(next);
        return seen.Count == total;
    }

    private static bool Touches(int[] region, int cell, int number)
    {
        foreach (var next in Neighbours(cell, 9))
            if (region[next] == number)
                return true;
        return false;
    }

    private static IEnumerable<int> Neighbours(int cell, int size)
    {
        if (cell >= size)
            yield return cell - size;
        if (cell < size * (size - 1))
            yield return cell + size;
        if (cell % size > 0)
            yield return cell - 1;
        if (cell % size < size - 1)
            yield return cell + 1;
    }
}
