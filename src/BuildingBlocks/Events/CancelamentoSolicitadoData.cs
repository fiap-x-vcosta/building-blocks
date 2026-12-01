namespace BuildingBlocks.Events;

public sealed class CancelamentoSolicitadoData
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }

    public required DateTimeOffset RequestedAt { get; init; }
}
