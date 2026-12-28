using System.Collections.Concurrent;
using Ledger.Contracts;
using Ledger.Contracts.Interfaces;

namespace Payments.Tests;

internal sealed class SimulatedCrashException : Exception { }

internal sealed class FakeLedger : ILedgerService
{
    private readonly ConcurrentDictionary<string, Guid> _posted = new();
    private int _postAttempts;

    public int PostAttempts => _postAttempts;
    public int PostedCount => _posted.Count;
    public TimeSpan Delay { get; set; }
    public bool ThrowInsufficientFunds { get; set; }
    public bool CrashAfterPosting { get; set; }   // money moves, then the process "dies"

    public async Task<TransferResult> PostTransferAsync(PostTransferCommand cmd, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _postAttempts);
        if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
        if (ThrowInsufficientFunds) throw new InsufficientFundsException(cmd.FromAccountId);

        var id = Guid.NewGuid();
        if (!_posted.TryAdd(cmd.Reference, id)) throw new DuplicateReferenceException(cmd.Reference);
        if (CrashAfterPosting) throw new SimulatedCrashException();
        return new TransferResult(id);
    }

    public Task<Guid?> FindTransactionByReferenceAsync(string reference, CancellationToken ct = default) =>
        Task.FromResult<Guid?>(_posted.TryGetValue(reference, out var id) ? id : null);

    public Task<AccountInfo> CreateAccountAsync(CreateAccountCommand command, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<AccountBalance> GetBalanceAsync(Guid accountId, CancellationToken ct = default) =>
        throw new NotSupportedException();
}