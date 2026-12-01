using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using BuildingBlocks.Tracing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace UnitTests.Messaging;

public class MessagingServiceCollectionExtensionsTests
{
    [Fact]
    public void AddBuildingBlocksMessaging_RegistersPublisherTransportAndPropagator()
    {
        var services = new ServiceCollection();

        services.AddBuildingBlocksMessaging(options => options.ProjectId = "demo-project");
        using var provider = services.BuildServiceProvider();

        Assert.IsType<GooglePubSubTransport>(provider.GetRequiredService<IPubSubTransport>());
        Assert.IsType<EventPublisher>(provider.GetRequiredService<IEventPublisher>());
        Assert.IsType<DatadogMessageTracePropagator>(provider.GetRequiredService<IMessageTracePropagator>());
        Assert.Equal("demo-project", provider.GetRequiredService<IOptions<PubSubOptions>>().Value.ProjectId);
    }

    [Fact]
    public void AddBuildingBlocksMessaging_WhenServicesNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            MessagingServiceCollectionExtensions.AddBuildingBlocksMessaging(null!));
    }

    [Fact]
    public void AddEventSubscriptionWorker_WhenSubscriptionIdBlank_Throws()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() =>
            services.AddEventSubscriptionWorker<CancelamentoSolicitadoData, StubConsumer>(" "));
    }

    [Fact]
    public void AddBuildingBlocksMessaging_WithoutConfigure_RegistersDefaultOptions()
    {
        var services = new ServiceCollection();

        services.AddBuildingBlocksMessaging();
        using var provider = services.BuildServiceProvider();

        Assert.Equal(string.Empty, provider.GetRequiredService<IOptions<PubSubOptions>>().Value.ProjectId);
        Assert.Equal("PubSub", PubSubOptions.SectionName);
    }

    [Fact]
    public void AddEventSubscriptionWorker_RegistersHostedService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IPubSubTransport, InMemoryPubSubTransport>();
        services.AddSingleton<IMessageTracePropagator, RecordingTracePropagator>();

        services.AddEventSubscriptionWorker<CancelamentoSolicitadoData, StubConsumer>("sub-cancelamento");
        using var provider = services.BuildServiceProvider();
        var hosted = provider.GetServices<IHostedService>().ToList();

        Assert.Contains(hosted, service => service is EventSubscriptionWorker<CancelamentoSolicitadoData>);
        Assert.IsType<StubConsumer>(provider.GetRequiredService<IIntegrationEventConsumer<CancelamentoSolicitadoData>>());
    }

    private sealed class StubConsumer : IIntegrationEventConsumer<CancelamentoSolicitadoData>
    {
        public string EventType => EventTypes.CancelamentoSolicitado;

        public Task HandleAsync(
            EventEnvelope<CancelamentoSolicitadoData> envelope,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
