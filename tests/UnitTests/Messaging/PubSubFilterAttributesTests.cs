using BuildingBlocks.Events;
using BuildingBlocks.Messaging;

namespace UnitTests.Messaging;

public class PubSubFilterAttributesTests
{
    private static readonly Guid VideoId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");

    [Fact]
    public void CopyFromData_Upload_CopiesEtapaAndResultado()
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        PubSubFilterAttributes.CopyFromData(
            new UploadVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Etapa = UploadEtapa.Persistencia,
                Resultado = UploadResultado.Sucesso,
                SignedReadUrl = "https://example/read"
            },
            attributes);

        Assert.Equal("persistencia", attributes["etapa"]);
        Assert.Equal("sucesso", attributes["resultado"]);
        Assert.False(attributes.ContainsKey("status"));
    }

    [Fact]
    public void CopyFromData_Processamento_CopiesStatus()
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        PubSubFilterAttributes.CopyFromData(
            new ProcessamentoVideoAtualizadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                Status = ProcessamentoStatus.Falha,
                Motivo = "ffmpeg exit 1"
            },
            attributes);

        Assert.Equal("falha", attributes["status"]);
        Assert.False(attributes.ContainsKey("etapa"));
        Assert.False(attributes.ContainsKey("resultado"));
    }

    [Fact]
    public void CopyFromData_Cancelamento_CopiesNoFilterAttributes()
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        PubSubFilterAttributes.CopyFromData(
            new CancelamentoSolicitadoData
            {
                VideoId = VideoId,
                UserId = UserId,
                RequestedAt = DateTimeOffset.UtcNow
            },
            attributes);

        Assert.Empty(attributes);
    }

    [Fact]
    public void CopyFromData_WhenDataNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PubSubFilterAttributes.CopyFromData<UploadVideoAtualizadoData>(
                null!,
                new Dictionary<string, string>()));
    }

    [Fact]
    public void CopyFromData_WhenAttributesNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PubSubFilterAttributes.CopyFromData(
                new CancelamentoSolicitadoData
                {
                    VideoId = VideoId,
                    UserId = UserId,
                    RequestedAt = DateTimeOffset.UtcNow
                },
                null!));
    }
}
