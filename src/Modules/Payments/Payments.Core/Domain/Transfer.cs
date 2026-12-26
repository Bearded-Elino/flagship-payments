using Payments.Core.Enums;

namespace Payments.Core.Domain;

internal sealed class Transfer
{
    // The state machine: for each status, the statuses it may move to.
    private static readonly IReadOnlyDictionary<TransferStatus, TransferStatus[]> Allowed =
        new Dictionary<TransferStatus, TransferStatus[]>
        {
            [TransferStatus.Initiated] = [TransferStatus.Pending, TransferStatus.Successful, TransferStatus.Failed],
            [TransferStatus.Pending] = [TransferStatus.Successful, TransferStatus.Failed],
            [TransferStatus.Successful] = [TransferStatus.Reversed],
            [TransferStatus.Failed] = [],
            [TransferStatus.Reversed] = []
        };

    private readonly List<TransferStatusChange> _history = new();

    private Transfer() { }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid FromAccountId { get; private set; }
    public Guid ToAccountId { get; private set; }
    public long Amount { get; private set; }                 // minor units
    public string Currency { get; private set; } = default!;
    public TransferStatus Status { get; private set; } = TransferStatus.Initiated;
    public string? FailureReason { get; private set; }
    public Guid? LedgerTransactionId { get; private set; }   // set once the money has moved
    public string IdempotencyKey { get; private set; } = default!;
    public string RequestHash { get; private set; } = default!;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;
    public uint Version { get; private set; }                // maps to Postgres xmin, for optimistic concurrency
    public IReadOnlyList<TransferStatusChange> History => _history;

    public static Transfer Initiate(
        Guid fromAccountId, Guid toAccountId, long amount, string currency,
        string idempotencyKey, string requestHash)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");
        if (fromAccountId == toAccountId)
            throw new ArgumentException("Cannot transfer to the same account.");
        if (currency is not { Length: 3 })
            throw new ArgumentException("Currency must be a 3-letter code.", nameof(currency));
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestHash);

        return new Transfer
        {
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            Amount = amount,
            Currency = currency.ToUpperInvariant(),
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash
        };
    }

    public void MarkPending() => Transition(TransferStatus.Pending, null);

    public void MarkSuccessful(Guid ledgerTransactionId)
    {
        Transition(TransferStatus.Successful, null);
        LedgerTransactionId = ledgerTransactionId;
    }

    public void MarkFailed(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Transition(TransferStatus.Failed, reason);
        FailureReason = reason;
    }

    public void MarkReversed(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Transition(TransferStatus.Reversed, reason);
    }

    private void Transition(TransferStatus to, string? reason)
    {
        if (!Allowed[Status].Contains(to))
            throw new InvalidTransferTransitionException(Status, to);

        _history.Add(TransferStatusChange.Create(Id, Status, to, reason));
        Status = to;
        UpdatedAt = DateTime.UtcNow;
    }
}