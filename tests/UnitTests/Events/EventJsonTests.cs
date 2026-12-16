using System.Globalization;
using System.Text.Json;
using BuildingBlocks.Events;

namespace UnitTests.Events;

public class EventJsonTests
{
    private static readonly Guid VideoId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");
    private static readonly Guid EventId = Guid.Parse("3f1c2a0e-7b4d-4e2a-9c11-0a6b8d2e4f10");
    private const string OccurredAtIso = "2026-11-20T00:00:00Z";
    private const string CorrelationId = "corr-demo-001";

    [Fact]
    public void Serialize_UploadTriagemSucesso_MatchesCatalogShape()
    {
        var envelope = CreateEnvelope(
            EventTypes.UploadVideoAtualizado,
            new UploadVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Etapa = UploadEtapa.Triagem,
                Resultado = UploadResultado.Sucesso
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var root = document.RootElement;
        var data = root.GetProperty("data");

        Assert.Equal(EventId, root.GetProperty("eventId").GetGuid());
        Assert.Equal(EventTypes.UploadVideoAtualizado, root.GetProperty("type").GetString());
        Assert.Equal(EventVersions.Current, root.GetProperty("version").GetInt32());
        Assert.Equal(CorrelationId, root.GetProperty("correlationId").GetString());
        Assert.Equal(
            OccurredAtIso,
            root.GetProperty("occurredAt").GetDateTimeOffset().UtcDateTime.ToString(
                "yyyy-MM-ddTHH:mm:ssZ",
                CultureInfo.InvariantCulture));
        Assert.Equal(VideoId, data.GetProperty("videoId").GetGuid());
        Assert.Equal(UserId, data.GetProperty("userId").GetGuid());
        Assert.Equal("triagem", data.GetProperty("etapa").GetString());
        Assert.Equal("sucesso", data.GetProperty("resultado").GetString());
        Assert.False(data.TryGetProperty("motivo", out _));
        Assert.False(data.TryGetProperty("signedReadUrl", out _));
    }

    [Fact]
    public void Serialize_UploadTriagemFalha_IncludesMotivo()
    {
        var envelope = CreateEnvelope(
            EventTypes.UploadVideoAtualizado,
            new UploadVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Etapa = UploadEtapa.Triagem,
                Resultado = UploadResultado.Falha,
                Motivo = "arquivo excede 1 GB"
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var data = document.RootElement.GetProperty("data");

        Assert.Equal("triagem", data.GetProperty("etapa").GetString());
        Assert.Equal("falha", data.GetProperty("resultado").GetString());
        Assert.Equal("arquivo excede 1 GB", data.GetProperty("motivo").GetString());
    }

    [Fact]
    public void Serialize_UploadPersistenciaSucesso_IncludesSignedReadUrlTotalFramesDuracaoETamanho()
    {
        var payload = new UploadVideoAtualizadoData
        {
            VideoId = VideoId,
            UserId = UserId,
            Etapa = UploadEtapa.Persistencia,
            Resultado = UploadResultado.Sucesso,
            SignedReadUrl = "https://storage.example/object?X-Goog-Signature=abc",
            TotalFrames = 1000,
            DuracaoSegundos = 125.5,
            TamanhoBytes = 10_485_760
        };
        var envelope = CreateEnvelope(EventTypes.UploadVideoAtualizado, payload);

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var data = document.RootElement.GetProperty("data");

        Assert.Equal("persistencia", data.GetProperty("etapa").GetString());
        Assert.Equal("sucesso", data.GetProperty("resultado").GetString());
        Assert.Equal(
            "https://storage.example/object?X-Goog-Signature=abc",
            data.GetProperty("signedReadUrl").GetString());
        Assert.Equal(
            "https://storage.example/object?X-Goog-Signature=abc",
            payload.SignedReadUrl);
        Assert.Equal(1000, data.GetProperty("totalFrames").GetInt32());
        Assert.Equal(1000, payload.TotalFrames);
        Assert.Equal(125.5, payload.DuracaoSegundos);
        Assert.Equal(10_485_760L, payload.TamanhoBytes);
        Assert.Equal(125.5, data.GetProperty("duracaoSegundos").GetDouble());
        Assert.Equal(10_485_760L, data.GetProperty("tamanhoBytes").GetInt64());
        Assert.False(data.TryGetProperty("motivo", out _));
    }

    [Fact]
    public void RoundTrip_UploadPersistenciaFalha_PreservesValues()
    {
        var envelope = CreateEnvelope(
            EventTypes.UploadVideoAtualizado,
            new UploadVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Etapa = UploadEtapa.Persistencia,
                Resultado = UploadResultado.Falha,
                Motivo = "falha ao gravar no frio"
            });

        var result = EventJson.Deserialize<UploadVideoAtualizadoData>(EventJson.Serialize(envelope));

        Assert.NotNull(result);
        Assert.Equal(envelope.EventId, result.EventId);
        Assert.Equal(VideoId, result.Data.VideoId);
        Assert.Equal(UserId, result.Data.UserId);
        Assert.Equal(UploadEtapa.Persistencia, result.Data.Etapa);
        Assert.Equal(UploadResultado.Falha, result.Data.Resultado);
        Assert.Equal("falha ao gravar no frio", result.Data.Motivo);
        Assert.Null(result.Data.SignedReadUrl);
    }

    [Fact]
    public void Serialize_ProcessamentoIniciado_MatchesCatalogShape()
    {
        var envelope = CreateEnvelope(
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Iniciado
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var root = document.RootElement;
        var data = root.GetProperty("data");

        Assert.Equal(EventTypes.ProcessamentoVideoAtualizado, root.GetProperty("type").GetString());
        Assert.Equal("iniciado", data.GetProperty("status").GetString());
        Assert.False(data.TryGetProperty("zipObjectKey", out _));
        Assert.False(data.TryGetProperty("motivo", out _));
    }

    [Fact]
    public void Serialize_ProcessamentoCriandoZip_MatchesCatalogShape()
    {
        var envelope = CreateEnvelope(
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.CriandoZip
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var data = document.RootElement.GetProperty("data");

        Assert.Equal("criandoZip", data.GetProperty("status").GetString());
        Assert.False(data.TryGetProperty("zipObjectKey", out _));
        Assert.False(data.TryGetProperty("motivo", out _));
    }

    [Fact]
    public void Serialize_ProcessamentoSucesso_IncludesZipObjectKey()
    {
        var envelope = CreateEnvelope(
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Sucesso,
                ZipObjectKey = $"frames/{VideoId}/resultado.zip"
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var data = document.RootElement.GetProperty("data");

        Assert.Equal("sucesso", data.GetProperty("status").GetString());
        Assert.Equal($"frames/{VideoId}/resultado.zip", data.GetProperty("zipObjectKey").GetString());
    }

    [Fact]
    public void Serialize_ProcessamentoFalha_IncludesMotivo()
    {
        var envelope = CreateEnvelope(
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Falha,
                Motivo = "ffmpeg exit 1"
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var data = document.RootElement.GetProperty("data");

        Assert.Equal("falha", data.GetProperty("status").GetString());
        Assert.Equal("ffmpeg exit 1", data.GetProperty("motivo").GetString());
    }

    [Fact]
    public void RoundTrip_ProcessamentoCancelado_PreservesStatus()
    {
        var envelope = CreateEnvelope(
            EventTypes.ProcessamentoVideoAtualizado,
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Cancelado
            });

        var result = EventJson.Deserialize<ProcessamentoVideoAtualizadoData>(EventJson.Serialize(envelope));

        Assert.NotNull(result);
        Assert.Equal(VideoId, result.Data.VideoId);
        Assert.Equal(UserId, result.Data.UserId);
        Assert.Equal(ProcessamentoStatus.Cancelado, result.Data.Status);
        Assert.Null(result.Data.Motivo);
        Assert.Null(result.Data.ZipObjectKey);
    }

    [Fact]
    public void Serialize_CancelamentoSolicitado_MatchesCatalogShape()
    {
        var envelope = CreateEnvelope(
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.Parse(OccurredAtIso, CultureInfo.InvariantCulture)
            });

        using var document = JsonDocument.Parse(EventJson.Serialize(envelope));
        var root = document.RootElement;
        var data = root.GetProperty("data");

        Assert.Equal(EventTypes.CancelamentoSolicitado, root.GetProperty("type").GetString());
        Assert.Equal(VideoId, data.GetProperty("videoId").GetGuid());
        Assert.Equal(UserId, data.GetProperty("userId").GetGuid());
        Assert.Equal(
            OccurredAtIso,
            data.GetProperty("requestedAt").GetDateTimeOffset().UtcDateTime.ToString(
                "yyyy-MM-ddTHH:mm:ssZ",
                CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RoundTrip_CancelamentoSolicitado_PreservesValues()
    {
        var requestedAt = DateTimeOffset.Parse("2026-11-20T12:34:56Z", CultureInfo.InvariantCulture);
        var envelope = CreateEnvelope(
            EventTypes.CancelamentoSolicitado,
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = requestedAt
            });

        var result = EventJson.Deserialize<CancelamentoSolicitadoData>(EventJson.Serialize(envelope));

        Assert.NotNull(result);
        Assert.Equal(VideoId, result.Data.VideoId);
        Assert.Equal(UserId, result.Data.UserId);
        Assert.Equal(requestedAt, result.Data.RequestedAt);
    }

    [Fact]
    public void TopicIds_AndEventTypes_MatchDocsCatalog()
    {
        Assert.Equal("upload-video-atualizado", TopicIds.UploadVideoAtualizado);
        Assert.Equal("processamento-video-atualizado", TopicIds.ProcessamentoVideoAtualizado);
        Assert.Equal("cancelamento-solicitado", TopicIds.CancelamentoSolicitado);

        Assert.Equal(TopicIds.UploadVideoAtualizado, EventTypes.UploadVideoAtualizado);
        Assert.Equal(TopicIds.ProcessamentoVideoAtualizado, EventTypes.ProcessamentoVideoAtualizado);
        Assert.Equal(TopicIds.CancelamentoSolicitado, EventTypes.CancelamentoSolicitado);
    }

    [Fact]
    public void Deserialize_RejectsIntegerEnumValues()
    {
        const string json = """
            {
              "eventId": "3f1c2a0e-7b4d-4e2a-9c11-0a6b8d2e4f10",
              "type": "upload-video-atualizado",
              "version": 1,
              "occurredAt": "2026-11-20T00:00:00Z",
              "data": {
                "videoId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1",
                "userId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1",
                "etapa": 0,
                "resultado": "sucesso"
              }
            }
            """;

        Assert.ThrowsAny<JsonException>(() => EventJson.Deserialize<UploadVideoAtualizadoData>(json));
    }

    private static EventEnvelope<T> CreateEnvelope<T>(string type, T data) =>
        new()
        {
            EventId = EventId,
            Type = type,
            Version = EventVersions.Current,
            OccurredAt = DateTimeOffset.Parse(OccurredAtIso, CultureInfo.InvariantCulture),
            CorrelationId = CorrelationId,
            Data = data
        };
}
