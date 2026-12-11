using BuildingBlocks.Events;
using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Messaging;

namespace UnitTests.Messaging;

public class EventPublisherTests
{
    private static readonly Guid VideoId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");

    [Fact]
    public async Task PublishAsync_Upload_SerializesEnvelopeAndCopiesFilterAttributes()
    {
        var transport = new InMemoryPubSubTransport();
        var propagator = new RecordingTracePropagator();
        var publisher = new EventPublisher(transport, propagator);
        var data = new UploadVideoAtualizadoData
        {
            VideoId = VideoId,
            UserId = UserId,
            Etapa = UploadEtapa.Persistencia,
            Resultado = UploadResultado.Sucesso,
            SignedReadUrl = "https://storage.example/object"
        };

        await publisher.PublishAsync(
            TopicIds.UploadVideoAtualizado,
            EventTypes.UploadVideoAtualizado,
            data);

        var published = transport.GetPublished(TopicIds.UploadVideoAtualizado);
        Assert.Single(published);
        var envelope = EventJson.Deserialize<UploadVideoAtualizadoData>(published[0].Data);
        Assert.NotNull(envelope);
        Assert.Equal(EventTypes.UploadVideoAtualizado, envelope.Type);
        Assert.Equal(EventVersions.Current, envelope.Version);
        Assert.False(string.IsNullOrWhiteSpace(envelope.CorrelationId));
        Assert.Equal(VideoId, envelope.Data.VideoId);
        Assert.Equal(EventTypes.UploadVideoAtualizado, published[0].Attributes["eventType"]);
        Assert.Equal(envelope.CorrelationId, published[0].Attributes[PubSubAttributeNames.CorrelationId]);
        Assert.Equal("persistencia", published[0].Attributes["etapa"]);
        Assert.Equal("sucesso", published[0].Attributes["resultado"]);
        Assert.Equal(1, propagator.InjectCalls);
        Assert.Equal(TopicIds.UploadVideoAtualizado, propagator.LastInjectedTopicId);
        Assert.Equal("1", published[0].Attributes["x-datadog-trace-id"]);
    }

    [Fact]
    public async Task PublishAsync_UsesCorrelationContext_WhenPresent()
    {
        const string expected = "corr-from-context";
        var transport = new InMemoryPubSubTransport();
        var publisher = new EventPublisher(transport, new RecordingTracePropagator());

        using (CorrelationContext.Begin(expected))
        {
            await publisher.PublishAsync(
                TopicIds.CancelamentoSolicitado,
                EventTypes.CancelamentoSolicitado,
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                });
        }

        var published = transport.GetPublished(TopicIds.CancelamentoSolicitado);
        var envelope = EventJson.Deserialize<CancelamentoSolicitadoData>(published[0].Data);
        Assert.NotNull(envelope);
        Assert.Equal(expected, envelope.CorrelationId);
        Assert.Equal(expected, published[0].Attributes[PubSubAttributeNames.CorrelationId]);
    }

    [Fact]
    public async Task PublishAsync_ExplicitCorrelationId_OverridesContext()
    {
        var transport = new InMemoryPubSubTransport();
        var publisher = new EventPublisher(transport, new RecordingTracePropagator());

        using (CorrelationContext.Begin("from-context"))
        {
            await publisher.PublishAsync(
                TopicIds.CancelamentoSolicitado,
                EventTypes.CancelamentoSolicitado,
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                },
                EventVersions.Current,
                "explicit-corr");
        }

        var published = transport.GetPublished(TopicIds.CancelamentoSolicitado);
        var envelope = EventJson.Deserialize<CancelamentoSolicitadoData>(published[0].Data);
        Assert.NotNull(envelope);
        Assert.Equal("explicit-corr", envelope.CorrelationId);
    }

    [Fact]
    public async Task PublishAsync_Processamento_CopiesStatusAttribute()
    {
        var transport = new InMemoryPubSubTransport();
        var publisher = new EventPublisher(transport, new RecordingTracePropagator());

        await publisher.PublishAsync(
            TopicIds.ProcessamentoVideoAtualizado,
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Iniciado
            });

        var published = transport.GetPublished(TopicIds.ProcessamentoVideoAtualizado);
        Assert.Single(published);
        Assert.Equal("iniciado", published[0].Attributes["status"]);
        Assert.False(published[0].Attributes.ContainsKey("etapa"));
    }

    [Fact]
    public async Task PublishAsync_Cancelamento_OmitsFilterAttributes()
    {
        var transport = new InMemoryPubSubTransport();
        var publisher = new EventPublisher(transport, new RecordingTracePropagator());

        await publisher.PublishAsync(
            TopicIds.CancelamentoSolicitado,
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.UtcNow
            });

        var published = transport.GetPublished(TopicIds.CancelamentoSolicitado);
        Assert.Single(published);
        Assert.Equal(EventTypes.CancelamentoSolicitado, published[0].Attributes["eventType"]);
        Assert.False(published[0].Attributes.ContainsKey("etapa"));
        Assert.False(published[0].Attributes.ContainsKey("resultado"));
        Assert.False(published[0].Attributes.ContainsKey("status"));
    }

    [Fact]
    public async Task PublishAsync_WithExplicitVersion_SetsEnvelopeVersion()
    {
        var transport = new InMemoryPubSubTransport();
        var publisher = new EventPublisher(transport, new RecordingTracePropagator());

        await publisher.PublishAsync(
            TopicIds.ProcessamentoVideoAtualizado,
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Sucesso,
                ZipObjectKey = "frames/a/resultado.zip"
            },
            version: 2);

        var published = transport.GetPublished(TopicIds.ProcessamentoVideoAtualizado);
        Assert.Single(published);
        var envelope = EventJson.Deserialize<ProcessamentoVideoAtualizadoData>(published[0].Data);
        Assert.NotNull(envelope);
        Assert.Equal(2, envelope.Version);
        Assert.Equal("frames/a/resultado.zip", envelope.Data.ZipObjectKey);
    }

    [Fact]
    public async Task PublishAsync_RejectsVersionBelowOne()
    {
        var publisher = new EventPublisher(new InMemoryPubSubTransport(), new RecordingTracePropagator());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            publisher.PublishAsync(
                TopicIds.CancelamentoSolicitado,
                EventTypes.CancelamentoSolicitado,
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                },
                version: 0));
    }

    [Fact]
    public async Task PublishAsync_RejectsEmptyTopicId()
    {
        var publisher = new EventPublisher(new InMemoryPubSubTransport(), new RecordingTracePropagator());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            publisher.PublishAsync(
                " ",
                EventTypes.CancelamentoSolicitado,
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                }));
    }

    [Fact]
    public async Task PublishAsync_RejectsEmptyEventType()
    {
        var publisher = new EventPublisher(new InMemoryPubSubTransport(), new RecordingTracePropagator());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            publisher.PublishAsync(
                TopicIds.CancelamentoSolicitado,
                " ",
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                }));
    }

    [Fact]
    public async Task PublishAsync_RejectsNullData()
    {
        var publisher = new EventPublisher(new InMemoryPubSubTransport(), new RecordingTracePropagator());

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            publisher.PublishAsync<CancelamentoSolicitadoData>(
                TopicIds.CancelamentoSolicitado,
                EventTypes.CancelamentoSolicitado,
                null!));
    }
}
