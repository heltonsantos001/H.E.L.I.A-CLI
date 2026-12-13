namespace HeltonAgent.UI;

public sealed class ThinkingIndicator : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _animation;

    private static readonly string[] Frames =
    {
        "⠋", "⠙", "⠹", "⠸",
        "⠼", "⠴", "⠦", "⠧",
        "⠇", "⠏"
    };

    public ThinkingIndicator(string message = "Helia está processando")
    {
        _animation = AnimateAsync(message);
    }

    private async Task AnimateAsync(string message)
    {
        int frame = 0;

        try
        {
            while (!_cancellation.Token.IsCancellationRequested)
            {
                Console.Write($"\r  \u001b[38;5;141m{Frames[frame]} {message}...\u001b[0m");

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
        _cancellation.Cancel();

        try
        {
            _animation.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
        }

        Console.Write("\r" + new string(' ', 60) + "\r");

        _cancellation.Dispose();
    }
}
