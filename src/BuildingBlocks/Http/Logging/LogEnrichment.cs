using Serilog.Context;

namespace BuildingBlocks.Http.Logging;

public static class LogEnrichment
{
    public static IDisposable Push(
        string? correlationId = null,
        Guid? userId = null,
        Guid? videoId = null,
        string? eventName = null)
    {
        var disposables = new List<IDisposable>(4);

        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            disposables.Add(LogContext.PushProperty(LogPropertyNames.CorrelationId, correlationId));
        }

        if (userId is { } uid)
        {
            disposables.Add(LogContext.PushProperty(LogPropertyNames.UserId, uid));
        }

        if (videoId is { } vid)
        {
            disposables.Add(LogContext.PushProperty(LogPropertyNames.VideoId, vid));
        }

        if (!string.IsNullOrWhiteSpace(eventName))
        {
            disposables.Add(LogContext.PushProperty(LogPropertyNames.EventName, eventName));
        }

        return new CompositeDisposable(disposables);
    }

    private sealed class CompositeDisposable(IReadOnlyList<IDisposable> disposables) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (var i = disposables.Count - 1; i >= 0; i--)
            {
                disposables[i].Dispose();
            }
        }
    }
}
