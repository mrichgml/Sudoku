namespace Sudoku.Engine.Solving;

internal static class Combinations
{
    /// <summary>Every way to choose <paramref name="size"/> items, keeping their order. The array is reused between results.</summary>
    public static IEnumerable<T[]> Of<T>(IReadOnlyList<T> items, int size)
    {
        if (items.Count < size)
            yield break;
        var index = new int[size];
        var chosen = new T[size];
        for (var i = 0; i < size; i++)
            index[i] = i;
        while (true)
        {
            for (var i = 0; i < size; i++)
                chosen[i] = items[index[i]];
            yield return chosen;

            var move = size - 1;
            while (move >= 0 && index[move] == items.Count - size + move)
                move--;
            if (move < 0)
                yield break;
            index[move]++;
            for (var i = move + 1; i < size; i++)
                index[i] = index[i - 1] + 1;
        }
    }
}
