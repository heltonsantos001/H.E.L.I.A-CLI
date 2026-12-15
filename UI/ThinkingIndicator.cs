using System.Diagnostics;

namespace HeltonAgent.UI;

public sealed class ThinkingIndicator : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _animation;
    private readonly object _lock = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private const int MinimumDisplayMilliseconds = 1500;

    private string _message;
    private bool _disposed;

    private static readonly string[] Frames =
    {
        "⠋", "⠙", "⠹", "⠸",
        "⠼", "⠴", "⠦", "⠧",
        "⠇", "⠏"
    };

    public ThinkingIndicator(string message = "Helia está processando")
    {
        _message = message;
        _animation = AnimateAsync();
    }

    public void Update(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || _disposed)
            return;

        lock (_lock)
        {
            _message = message.Replace("\r", " ").Replace("\n", " ");
        }
    }

    private async Task AnimateAsync()
    {
        int frame = 0;

        try
        {
            while (!_cancellation.Token.IsCancellationRequested)
            {
                string message;

                lock (_lock)
                {
                    message = _message;
                }

                Console.Write(
                    $"\r\u001b[2K  \u001b[38;5;255m{Frames[frame]} {message}...\u001b[0m"
                );

                frame = (frame + 1) % Frames.Length;

                await Task.Delay(100, _cancellation.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        int remaining = MinimumDisplayMilliseconds -
            (int)_stopwatch.ElapsedMilliseconds;

        if (remaining > 0)
            Task.Delay(remaining).GetAwaiter().GetResult();

        _cancellation.Cancel();

        try
        {
            _animation.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
        }

        Console.Write("\r\u001b[2K");
        _cancellation.Dispose();
    }
}
