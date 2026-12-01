namespace BuildingBlocks.Events;

public sealed class ProcessamentoVideoAtualizadoData
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }

    public required ProcessamentoStatus Status { get; init; }

    public string? ZipObjectKey { get; init; }

    public string? Motivo { get; init; }
}
