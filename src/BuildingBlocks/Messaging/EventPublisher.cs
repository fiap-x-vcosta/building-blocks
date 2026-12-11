using BuildingBlocks.Events;
using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Logging;
using BuildingBlocks.Tracing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BuildingBlocks.Messaging;

public sealed partial class EventPublisher(
    IPubSubTransport transport,
    IMessageTracePropagator tracePropagator,
    ILogger<EventPublisher>? logger = null) : IEventPublisher
{
    private readonly ILogger<EventPublisher> _logger = logger ?? NullLogger<EventPublisher>.Instance;

    public Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        CancellationToken cancellationToken = default) =>
        PublishAsync(topicId, eventType, data, EventVersions.Current, correlationId: null, cancellationToken);

    public Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        int version,
        CancellationToken cancellationToken = default) =>
        PublishAsync(topicId, eventType, data, version, correlationId: null, cancellationToken);

    public async Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        int version,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topicId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);

        var resolvedCorrelationId = ResolveCorrelationId(correlationId);

        var envelope = new EventEnvelope<TData>
        {
            EventId = Guid.NewGuid(),
            Type = eventType,
            Version = version,
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = resolvedCorrelationId,
            Data = data
        };

        var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PubSubAttributeNames.EventType] = eventType,
            [PubSubAttributeNames.CorrelationId] = resolvedCorrelationId
        };
        PubSubFilterAttributes.CopyFromData(data, attributes);
        tracePropagator.Inject(attributes, topicId);

        await transport.PublishAsync(
            topicId,
            EventJson.Serialize(envelope),
            attributes,
            cancellationToken);

        using (LogEnrichment.Push(
                   correlationId: resolvedCorrelationId,
                   eventName: ObservabilityEventNames.MensageriaMensagemPublicada))
        {
            LogPublished(_logger, topicId, eventType, envelope.EventId);
        }
    }

    private static string ResolveCorrelationId(string? correlationId)
    {
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            return correlationId;
        }

        var fromContext = CorrelationContext.Current;
        if (!string.IsNullOrWhiteSpace(fromContext))
        {
            return fromContext;
        }

        return Guid.NewGuid().ToString("N");
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Mensagem publicada no tópico {TopicId} tipo {EventType} eventId {EventId}")]
    private static partial void LogPublished(
        ILogger logger,
        string topicId,
        string eventType,
        Guid eventId);
}
