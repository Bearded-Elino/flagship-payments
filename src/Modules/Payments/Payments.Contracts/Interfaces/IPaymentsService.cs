namespace Payments.Contracts.Interfaces;

public interface IPaymentsService
{
    Task<CreateTransferResult> CreateTransferAsync(CreateTransferCommand command, CancellationToken ct = default);
    Task<TransferView> GetTransferAsync(Guid transferId, CancellationToken ct = default);
    Task<int> RecoverStuckTransfersAsync(TimeSpan olderThan, CancellationToken ct = default);
}

public sealed record CreateTransferCommand(
    string IdempotencyKey, Guid FromAccountId, Guid ToAccountId, long Amount, string Currency);

public sealed record CreateTransferResult(TransferView Transfer, bool IsReplay);

public sealed record TransferView(
    Guid TransferId, Guid FromAccountId, Guid ToAccountId, long Amount, string Currency,
    string Status, string? FailureReason, Guid? LedgerTransactionId,
    DateTime CreatedAt, DateTime UpdatedAt);

public sealed class IdempotencyKeyReusedException(string key) : Exception($"Idempotency key '{key}' was already used with a different request.");

public sealed class TransferInProgressException(Guid transferId) : Exception($"Transfer {transferId} is still being processed. Retry shortly.");

public sealed class TransferNotFoundException(Guid transferId) : Exception($"Transfer {transferId} was not found.");