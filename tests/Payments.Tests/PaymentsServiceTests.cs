using Ledger.Contracts;
using Payments.Contracts;
using Payments.Contracts.Interfaces;
using Payments.Core.Enums;

namespace Payments.Tests;

public class PaymentsServiceTests
{
    private static string NewKey() => $"k-{Guid.NewGuid()}";

    private static CreateTransferCommand Cmd(string key, long amount = 1000) =>
        new(key, Guid.NewGuid(), Guid.NewGuid(), amount, "NGN");

    [Fact]
    public async Task New_transfer_is_posted_to_the_ledger_and_marked_successful()
    {
        var host = await PaymentsTestHost.CreateAsync();
        var key = NewKey();

        var result = await host.CreateAsync(Cmd(key));

        Assert.False(result.IsReplay);
        Assert.Equal("Successful", result.Transfer.Status);
        Assert.NotNull(result.Transfer.LedgerTransactionId);
        Assert.Equal(1, host.Ledger.PostAttempts);
        Assert.Single((await host.LoadByKeyAsync(key)).History);
    }

    [Fact]
    public async Task Same_key_and_same_request_returns_the_original_transfer_without_posting_again()
    {
        var host = await PaymentsTestHost.CreateAsync();
        var cmd = Cmd(NewKey());

        var first = await host.CreateAsync(cmd);
        var second = await host.CreateAsync(cmd);

        Assert.True(second.IsReplay);
        Assert.Equal(first.Transfer.TransferId, second.Transfer.TransferId);
        Assert.Equal(1, host.Ledger.PostAttempts);
    }

    [Fact]
    public async Task Same_key_with_a_different_request_is_rejected()
    {
        var host = await PaymentsTestHost.CreateAsync();
        var cmd = Cmd(NewKey());
        await host.CreateAsync(cmd);

        await Assert.ThrowsAsync<IdempotencyKeyReusedException>(() => host.CreateAsync(cmd with { Amount = 2000 }));

        Assert.Equal(1, host.Ledger.PostAttempts);
    }

    [Fact]
    public async Task Twenty_parallel_requests_with_one_key_create_exactly_one_transfer()
    {
        var host = await PaymentsTestHost.CreateAsync();
        host.Ledger.Delay = TimeSpan.FromMilliseconds(300);   // keeps the winner busy so the others overlap
        var key = NewKey();
        var cmd = Cmd(key);
        var start = new TaskCompletionSource();

        var tasks = Enumerable.Range(0, 20).Select(_ => Task.Run<CreateTransferResult?>(async () =>
        {
            await start.Task;
            try { return await host.CreateAsync(cmd); }
            catch (TransferInProgressException) { return null; }
        })).ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        var completed = results.Where(r => r is not null).Select(r => r!).ToList();
        Assert.Equal(1, completed.Count(r => !r.IsReplay));
        Assert.Single(completed.Select(r => r.Transfer.TransferId).Distinct());
        Assert.Equal(1, host.Ledger.PostAttempts);
        Assert.Equal(1, await host.CountByKeyAsync(key));
    }

    [Fact]
    public async Task Insufficient_funds_gives_a_Failed_transfer_and_a_retry_returns_the_same_one()
    {
        var host = await PaymentsTestHost.CreateAsync();
        host.Ledger.ThrowInsufficientFunds = true;
        var cmd = Cmd(NewKey());

        var first = await host.CreateAsync(cmd);
        var second = await host.CreateAsync(cmd);

        Assert.Equal("Failed", first.Transfer.Status);
        Assert.Equal("Insufficient funds.", first.Transfer.FailureReason);
        Assert.True(second.IsReplay);
        Assert.Equal(first.Transfer.TransferId, second.Transfer.TransferId);
        Assert.Equal(1, host.Ledger.PostAttempts);
    }

    [Fact]
    public async Task Crash_after_money_moved_leaves_the_transfer_Initiated_and_recovery_completes_it_without_double_posting()
    {
        var host = await PaymentsTestHost.CreateAsync();
        var key = NewKey();
        var cmd = Cmd(key);

        host.Ledger.CrashAfterPosting = true;
        await Assert.ThrowsAsync<SimulatedCrashException>(() => host.CreateAsync(cmd));

        // Unknown outcome: it must NOT be marked Failed.
        var stuck = await host.LoadByKeyAsync(key);
        Assert.Equal(TransferStatus.Initiated, stuck.Status);

        // The money did move: the ledger has a transaction under this transfer's reference.
        var reference = stuck.Id.ToString("N");
        var originalLedgerTransaction = await host.Ledger.FindTransactionByReferenceAsync(reference);
        Assert.NotNull(originalLedgerTransaction);

        // A retry meanwhile is told it is still in progress.
        await Assert.ThrowsAsync<TransferInProgressException>(() => host.CreateAsync(cmd));

        host.Ledger.CrashAfterPosting = false;
        var recovered = await host.RecoverAsync(TimeSpan.Zero);

        Assert.True(recovered >= 1);
        var done = await host.LoadByKeyAsync(key);
        Assert.Equal(TransferStatus.Successful, done.Status);

        // Completed with the ORIGINAL ledger transaction, not a second posting.
        Assert.Equal(originalLedgerTransaction, done.LedgerTransactionId);
    }
    [Fact]
    public async Task Unknown_transfer_is_not_found()
    {
        var host = await PaymentsTestHost.CreateAsync();

        await Assert.ThrowsAsync<TransferNotFoundException>(() => host.GetAsync(Guid.NewGuid()));
    }
}