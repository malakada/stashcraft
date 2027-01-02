namespace Stashcraft.Infrastructure.Universalis;

/// <summary>
/// Keeps requests well inside what Universalis allows, which is 25 a second and 8 connections.
/// The limit is for each address, and other plugins on the same computer share it.
/// </summary>
internal sealed class RequestGate(Func<TimeSpan, CancellationToken, Task> wait, TimeProvider time) : IDisposable
{
    private const int AtOnce = 4;
    private static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(100);

    private readonly SemaphoreSlim slots = new(AtOnce);
    private readonly Lock gate = new();
    private DateTimeOffset nextStart;

    public async Task<T> Run<T>(Func<Task<T>> request, CancellationToken cancellation)
    {
        await slots.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            TimeSpan delay;
            lock (gate)
            {
                var now = time.GetUtcNow();
                var start = nextStart > now ? nextStart : now;
                nextStart = start + Spacing;
                delay = start - now;
            }

            if (delay > TimeSpan.Zero)
                await wait(delay, cancellation).ConfigureAwait(false);
            return await request().ConfigureAwait(false);
        }
        finally
        {
            slots.Release();
        }
    }

    /// <summary>Holds every request back, after the server says it has had too many.</summary>
    public void Pause(TimeSpan length)
    {
        lock (gate)
        {
            var until = time.GetUtcNow() + length;
            if (until > nextStart)
                nextStart = until;
        }
    }

    public void Dispose() => slots.Dispose();
}
