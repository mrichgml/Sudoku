namespace Sudoku.App.Tests;

public sealed class OnlyGameTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sudoku-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task A_newer_Sudoku_waits_for_the_older_one_to_close()
    {
        var older = OnlyGame.TakeOver(_folder, TimeSpan.Zero);
        Assert.True(older.IsAlone);
        Assert.False(older.Replaced.IsCompleted);

        var newer = Task.Run(() => OnlyGame.TakeOver(_folder, TimeSpan.FromSeconds(20)), TestContext.Current.CancellationToken);
        await older.Replaced.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(newer.IsCompleted); // The older one may still be saving.
        older.Dispose();

        using var taken = await newer;
        Assert.True(taken.IsAlone);
        Assert.False(taken.Replaced.IsCompleted);
    }

    [Fact]
    public void A_stuck_Sudoku_does_not_stop_a_new_one()
    {
        using var stuck = OnlyGame.TakeOver(_folder, TimeSpan.Zero);
        using var newer = OnlyGame.TakeOver(_folder, TimeSpan.FromMilliseconds(300));
        Assert.False(newer.IsAlone);
    }
}
