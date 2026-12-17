using System.Runtime.CompilerServices;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnitTests.Messaging;

public class EventSubscriptionWorkerTests
{
    private static readonly Guid VideoId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2");

    [Fact]
    public async Task ExecuteAsync_AcksWhenHandlerSucceeds()
    {
        const string subscriptionId = "sub-cancelamento";
        var transport = new InMemoryPubSubTransport();
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);

        var handler = new RecordingCancelamentoHandler();
        var propagator = new RecordingTracePropagator();
        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            handler,
            propagator,
            subscriptionId,
            NullLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var run = worker.StartAsync(cts.Token);

        var publisher = new EventPublisher(transport, propagator);

        await publisher.PublishAsync(
            TopicIds.CancelamentoSolicitado,
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.UtcNow
            });

        await WaitForAsync(() => handler.Calls.Count > 0, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await run;

        Assert.Single(handler.Calls);
        Assert.Equal(VideoId, handler.Calls[0].Data.VideoId);
        Assert.False(string.IsNullOrWhiteSpace(handler.Calls[0].CorrelationId));
        Assert.Equal(EventVersions.Current, handler.Calls[0].Version);
        Assert.True(propagator.ConsumerScopeCalls >= 1);
    }

    [Fact]
    public async Task ExecuteAsync_StopsCleanlyWhenSubscriptionCompletes()
    {
        const string subscriptionId = "sub-complete-cleanly";
        var transport = new CompletingTrackingTransport();
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);

        var handler = new RecordingCancelamentoHandler();
        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            handler,
            new RecordingTracePropagator(),
            subscriptionId,
            NullLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>.Instance);

        var run = worker.StartAsync(CancellationToken.None);

        await new EventPublisher(transport, new RecordingTracePropagator()).PublishAsync(
            TopicIds.CancelamentoSolicitado,
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.UtcNow
            });

        await WaitForAsync(() => handler.Calls.Count > 0, TimeSpan.FromSeconds(2));
        transport.Complete(subscriptionId);
        await run;

        Assert.Single(handler.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_NacksWhenBodyIsInvalidJson()
    {
        const string subscriptionId = "sub-invalid-json";
        var transport = new TrackingTransport();
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);
        var logger = new CapturingLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>();

        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            new RecordingCancelamentoHandler(),
            new RecordingTracePropagator(),
            subscriptionId,
            logger);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var run = worker.StartAsync(cts.Token);

        await transport.PublishAsync(
            TopicIds.CancelamentoSolicitado,
            "not-json",
            new Dictionary<string, string>(),
            CancellationToken.None);

        await WaitForAsync(() => transport.Nacked.Count > 0, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await run;

        Assert.Single(transport.Nacked);
        Assert.Contains(logger.Entries, entry => entry.LogLevel == LogLevel.Error);
    }

    [Fact]
    public async Task ExecuteAsync_NacksWhenBodyIsJsonNull()
    {
        const string subscriptionId = "sub-json-null";
        var transport = new TrackingTransport();
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);

        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            new RecordingCancelamentoHandler(),
            new RecordingTracePropagator(),
            subscriptionId,
            NullLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var run = worker.StartAsync(cts.Token);

        await transport.PublishAsync(
            TopicIds.CancelamentoSolicitado,
            "null",
            new Dictionary<string, string>(),
            CancellationToken.None);

        await WaitForAsync(() => transport.Nacked.Count > 0, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await run;

        Assert.Single(transport.Nacked);
    }

    [Fact]
    public async Task ExecuteAsync_NacksWhenEventTypeDoesNotMatch()
    {
        const string subscriptionId = "sub-mismatch";
        var transport = new TrackingTransport();
        transport.BindSubscription(TopicIds.UploadVideoAtualizado, subscriptionId);

        var handler = new RecordingUploadHandler();
        var worker = new EventSubscriptionWorker<UploadVideoAtualizadoData>(
            transport,
            handler,
            new RecordingTracePropagator(),
            subscriptionId,
            NullLogger<EventSubscriptionWorker<UploadVideoAtualizadoData>>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var run = worker.StartAsync(cts.Token);

        var wrongEnvelope = new EventEnvelope<UploadVideoAtualizadoData>
        {
            EventId = Guid.NewGuid(),
            Type = EventTypes.ProcessamentoVideoAtualizado,
            Version = EventVersions.Current,
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = "corr-mismatch",
            Data = new UploadVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Etapa = UploadEtapa.Triagem,
                Resultado = UploadResultado.Sucesso
            }
        };

        await transport.PublishAsync(
            TopicIds.UploadVideoAtualizado,
            EventJson.Serialize(wrongEnvelope),
            new Dictionary<string, string> { ["eventType"] = EventTypes.ProcessamentoVideoAtualizado },
            CancellationToken.None);

        await WaitForAsync(() => transport.Nacked.Count > 0, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await run;

        Assert.Empty(handler.Calls);
        Assert.Single(transport.Nacked);
    }

    [Fact]
    public async Task ExecuteAsync_RetriesSubscribeAfterTransientFailure()
    {
        const string subscriptionId = "sub-retry-subscribe";
        var transport = new FlakySubscribeTransport(failuresBeforeSuccess: 1);
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);
        var logger = new CapturingLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>();
        var handler = new RecordingCancelamentoHandler();

        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            handler,
            new RecordingTracePropagator(),
            subscriptionId,
            logger);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var run = worker.StartAsync(cts.Token);

        await WaitForAsync(
            () => logger.Entries.Exists(entry =>
                entry.LogLevel == LogLevel.Error
                && entry.Message.Contains("interrompido", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(2));

        await new EventPublisher(transport, new RecordingTracePropagator()).PublishAsync(
            TopicIds.CancelamentoSolicitado,
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.UtcNow
            });

        await WaitForAsync(() => handler.Calls.Count > 0, TimeSpan.FromSeconds(6));
        await cts.CancelAsync();
        await run;

        Assert.True(transport.SubscribeAttempts >= 2);
        Assert.Single(handler.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_StopsDuringRetryDelayWhenCancelled()
    {
        const string subscriptionId = "sub-retry-cancel";
        var transport = new FlakySubscribeTransport(failuresBeforeSuccess: int.MaxValue);
        transport.BindSubscription(TopicIds.CancelamentoSolicitado, subscriptionId);
        var logger = new CapturingLogger<EventSubscriptionWorker<CancelamentoSolicitadoData>>();

        var worker = new EventSubscriptionWorker<CancelamentoSolicitadoData>(
            transport,
            new RecordingCancelamentoHandler(),
            new RecordingTracePropagator(),
            subscriptionId,
            logger);

        using var cts = new CancellationTokenSource();
        var run = worker.StartAsync(cts.Token);

        await WaitForAsync(
            () => logger.Entries.Exists(entry =>
                entry.LogLevel == LogLevel.Error
                && entry.Message.Contains("interrompido", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(2));

        await cts.CancelAsync();
        await run;

        Assert.True(transport.SubscribeAttempts >= 1);
    }

    private static async Task WaitForAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("Condition was not met before timeout.");
    }

    private sealed class RecordingCancelamentoHandler : IIntegrationEventConsumer<CancelamentoSolicitadoData>
    {
        public string EventType => EventTypes.CancelamentoSolicitado;

        public List<EventEnvelope<CancelamentoSolicitadoData>> Calls { get; } = [];

        public Task HandleAsync(
            EventEnvelope<CancelamentoSolicitadoData> envelope,
            CancellationToken cancellationToken)
        {
            Calls.Add(envelope);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingUploadHandler : IIntegrationEventConsumer<UploadVideoAtualizadoData>
    {
        public string EventType => EventTypes.UploadVideoAtualizado;

        public List<EventEnvelope<UploadVideoAtualizadoData>> Calls { get; } = [];

        public Task HandleAsync(
            EventEnvelope<UploadVideoAtualizadoData> envelope,
            CancellationToken cancellationToken)
        {
            Calls.Add(envelope);
            return Task.CompletedTask;
        }
    }

    private class TrackingTransport : InMemoryPubSubTransport
    {
        public List<string> Nacked { get; } = [];

        public override Task NegativeAcknowledgeAsync(
            string subscriptionId,
            string messageId,
            CancellationToken cancellationToken)
        {
            Nacked.Add(messageId);
            return base.NegativeAcknowledgeAsync(subscriptionId, messageId, cancellationToken);
        }
    }

    private sealed class CompletingTrackingTransport : TrackingTransport
    {
        public void Complete(string subscriptionId)
        {
            var field = typeof(InMemoryPubSubTransport)
                .GetField(
                    "_subscriptions",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(field);
            var subscriptions = (System.Collections.Concurrent.ConcurrentDictionary<
                string,
                System.Threading.Channels.Channel<PubSubMessage>>)field.GetValue(this)!;
            Assert.True(subscriptions.TryGetValue(subscriptionId, out var channel));
            channel.Writer.TryComplete();
        }
    }

    private sealed class FlakySubscribeTransport : IPubSubTransport
    {
        private readonly InMemoryPubSubTransport _inner = new();
        private int _failuresRemaining;

        public FlakySubscribeTransport(int failuresBeforeSuccess)
        {
            _failuresRemaining = failuresBeforeSuccess;
        }

        public int SubscribeAttempts { get; private set; }

        public void BindSubscription(string topicId, string subscriptionId) =>
            _inner.BindSubscription(topicId, subscriptionId);

        public Task PublishAsync(
            string topicId,
            string data,
            IReadOnlyDictionary<string, string> attributes,
            CancellationToken cancellationToken) =>
            _inner.PublishAsync(topicId, data, attributes, cancellationToken);

        public async IAsyncEnumerable<PubSubMessage> SubscribeAsync(
            string subscriptionId,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            SubscribeAttempts++;
            if (_failuresRemaining > 0)
            {
                _failuresRemaining--;
                throw new InvalidOperationException("subscribe transient failure");
            }

            await foreach (var message in _inner.SubscribeAsync(subscriptionId, cancellationToken))
            {
                yield return message;
            }
        }

        public Task AcknowledgeAsync(
            string subscriptionId,
            string messageId,
            CancellationToken cancellationToken) =>
            _inner.AcknowledgeAsync(subscriptionId, messageId, cancellationToken);

        public Task NegativeAcknowledgeAsync(
            string subscriptionId,
            string messageId,
            CancellationToken cancellationToken) =>
            _inner.NegativeAcknowledgeAsync(subscriptionId, messageId, cancellationToken);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel LogLevel, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
