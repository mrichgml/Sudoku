using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace Sudoku.App;

/// <summary>
/// Makes sure that only one Sudoku is open. Starting it again asks the one already open to save and close,
/// so two windows never play different games or overwrite each other's save.
/// </summary>
public sealed class OnlyGame : IDisposable
{
    private readonly FileStream? _lock;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _replaced = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private OnlyGame(FileStream? held, string pipe)
    {
        _lock = held;
        if (held is not null)
            _ = ListenAsync(pipe);
    }

    /// <summary>Completes when a newer Sudoku wants to take over.</summary>
    public Task Replaced => _replaced.Task;

    /// <summary>Whether no other Sudoku is using the folder.</summary>
    public bool IsAlone => _lock is not null;

    /// <summary>Closes any Sudoku that uses this save folder, waiting until it has gone. After <paramref name="patience"/> it opens regardless.</summary>
    public static OnlyGame TakeOver(string folder, TimeSpan patience)
    {
        // The system frees the lock even if the other Sudoku crashes.
        var pipe = "Sudoku-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder))))[..16];
        for (var watch = Stopwatch.StartNew(); ;)
        {
            try
            {
                Directory.CreateDirectory(folder);
                return new(new FileStream(Path.Combine(folder, "open.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), pipe);
            }
            catch (UnauthorizedAccessException)
            {
                return new(null, pipe); // Nothing can be saved here, so there is nothing to protect.
            }
            catch (IOException)
            {
                if (watch.Elapsed > patience)
                    return new(null, pipe);
                AskToClose(pipe);
                Thread.Sleep(50);
            }
        }
    }

    private static void AskToClose(string pipe)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(200); // Connecting is the whole message.
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // It is already closing, or not listening yet. The caller tries again.
        }
    }

    private async Task ListenAsync(string pipe)
    {
        try
        {
            using var server = new NamedPipeServerStream(pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
            _replaced.TrySetResult();
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            // Without the pipe, a second Sudoku waits for its patience to run out and then opens anyway.
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        _lock?.Dispose();
    }
}
