namespace BuildingBlocks.Events;

public sealed class UploadVideoAtualizadoData
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }

    public required UploadEtapa Etapa { get; init; }

    public required UploadResultado Resultado { get; init; }

    public string? Motivo { get; init; }

    public string? SignedReadUrl { get; init; }

    public int? TotalFrames { get; init; }

    public double? DuracaoSegundos { get; init; }

    public long? TamanhoBytes { get; init; }
}
