using BuildingBlocks.Events;
using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Logging;
using BuildingBlocks.Tracing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Messaging;

public sealed partial class EventSubscriptionWorker<TData>(
    IPubSubTransport transport,
    IIntegrationEventConsumer<TData> handler,
    IMessageTracePropagator tracePropagator,
    string subscriptionId,
    ILogger<EventSubscriptionWorker<TData>> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await foreach (var message in transport.SubscribeAsync(subscriptionId, stoppingToken))
                {
                    try
                    {
                        await ProcessMessageAsync(message, stoppingToken);
                        await transport.AcknowledgeAsync(subscriptionId, message.Id, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        using (LogEnrichment.Push(
                                   correlationId: TryGetCorrelationId(message.Attributes),
                                   eventName: ObservabilityEventNames.MensageriaMensagemProcessamentoFalhou))
                        {
                            LogProcessingFailed(logger, message.Id, subscriptionId, ex);
                        }

                        await transport.NegativeAcknowledgeAsync(subscriptionId, message.Id, stoppingToken);
                    }
                }

                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSubscriptionLoopFailed(logger, subscriptionId, ex);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task ProcessMessageAsync(PubSubMessage message, CancellationToken cancellationToken)
    {
        using var scope = tracePropagator.StartConsumerScope(
            $"pubsub.consume {handler.EventType}",
            message.Attributes);

        var envelope = EventJson.Deserialize<TData>(message.Data)
            ?? throw new InvalidOperationException("Corpo da mensagem Pub/Sub não é um envelope de evento válido.");

        if (!string.Equals(envelope.Type, handler.EventType, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Tipo de evento '{envelope.Type}' não corresponde ao handler '{handler.EventType}'.");
        }

        var correlationId = ResolveCorrelationId(envelope, message.Attributes);

        using (CorrelationContext.Begin(correlationId))
        using (LogEnrichment.Push(correlationId: correlationId))
        {
            await handler.HandleAsync(envelope, cancellationToken);
        }
    }

    private static string ResolveCorrelationId(
        EventEnvelope<TData> envelope,
        IDictionary<string, string> attributes)
    {
        if (!string.IsNullOrWhiteSpace(envelope.CorrelationId))
        {
            return envelope.CorrelationId;
        }

        return TryGetCorrelationId(attributes) ?? Guid.NewGuid().ToString("N");
    }

    private static string? TryGetCorrelationId(IDictionary<string, string> attributes)
    {
        if (attributes.TryGetValue(PubSubAttributeNames.CorrelationId, out var value)
            && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return null;
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Falha ao processar mensagem Pub/Sub {MessageId} na subscription {SubscriptionId}")]
    private static partial void LogProcessingFailed(
        ILogger logger,
        string messageId,
        string subscriptionId,
        Exception exception);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Error,
        Message = "Loop de subscription Pub/Sub {SubscriptionId} interrompido; nova tentativa em breve")]
    private static partial void LogSubscriptionLoopFailed(
        ILogger logger,
        string subscriptionId,
        Exception exception);
}
