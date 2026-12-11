namespace BuildingBlocks.Messaging;

public interface IEventPublisher
{
    Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        CancellationToken cancellationToken = default);

    Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        int version,
        CancellationToken cancellationToken = default);

    Task PublishAsync<TData>(
        string topicId,
        string eventType,
        TData data,
        int version,
        string? correlationId,
        CancellationToken cancellationToken = default);
}
