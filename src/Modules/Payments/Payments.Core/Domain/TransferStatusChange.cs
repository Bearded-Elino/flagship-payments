using Payments.Core.Enums;

internal sealed class TransferStatusChange
{
    private TransferStatusChange() { }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TransferId { get; private set; }
    public TransferStatus FromStatus { get; private set; }
    public TransferStatus ToStatus { get; private set; }
    public string? Reason { get; private set; }
    public DateTime At { get; private set; } = DateTime.UtcNow;

    public static TransferStatusChange Create(Guid transferId, TransferStatus from, TransferStatus to, string? reason)
        => new() { TransferId = transferId, FromStatus = from, ToStatus = to, Reason = reason };
}