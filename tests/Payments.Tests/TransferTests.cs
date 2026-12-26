using Payments.Core;
using Payments.Core.Domain;
using Payments.Core.Enums;

namespace Payments.Tests;

public class TransferTests
{
    private static Transfer New() =>
        Transfer.Initiate(Guid.NewGuid(), Guid.NewGuid(), 1000, "ngn", "key-1", "hash-1");

    [Fact]
    public void New_transfer_is_Initiated_with_normalised_currency_and_no_history()
    {
        var t = New();

        Assert.Equal(TransferStatus.Initiated, t.Status);
        Assert.Equal("NGN", t.Currency);
        Assert.Empty(t.History);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_amount_is_rejected(long amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Transfer.Initiate(Guid.NewGuid(), Guid.NewGuid(), amount, "NGN", "k", "h"));
    }

    [Fact]
    public void Transfer_to_the_same_account_is_rejected()
    {
        var id = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => Transfer.Initiate(id, id, 100, "NGN", "k", "h"));
    }

    [Fact]
    public void Bad_currency_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            Transfer.Initiate(Guid.NewGuid(), Guid.NewGuid(), 100, "NAIRA", "k", "h"));
    }

    [Fact]
    public void Blank_idempotency_key_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            Transfer.Initiate(Guid.NewGuid(), Guid.NewGuid(), 100, "NGN", " ", "h"));
    }

    [Fact]
    public void Direct_success_stores_the_ledger_transaction_and_one_history_row()
    {
        var t = New();
        var ledgerId = Guid.NewGuid();

        t.MarkSuccessful(ledgerId);

        Assert.Equal(TransferStatus.Successful, t.Status);
        Assert.Equal(ledgerId, t.LedgerTransactionId);
        var change = Assert.Single(t.History);
        Assert.Equal(TransferStatus.Initiated, change.FromStatus);
        Assert.Equal(TransferStatus.Successful, change.ToStatus);
    }

    [Fact]
    public void Pending_then_success_records_each_step_in_order()
    {
        var t = New();

        t.MarkPending();
        t.MarkSuccessful(Guid.NewGuid());

        Assert.Equal(
            [TransferStatus.Pending, TransferStatus.Successful],
            t.History.Select(h => h.ToStatus).ToArray());
    }

    [Fact]
    public void Failure_records_the_reason()
    {
        var t = New();

        t.MarkFailed("insufficient funds");

        Assert.Equal(TransferStatus.Failed, t.Status);
        Assert.Equal("insufficient funds", t.FailureReason);
        Assert.Null(t.LedgerTransactionId);
    }

    [Fact]
    public void Successful_transfer_can_be_reversed()
    {
        var t = New();
        t.MarkSuccessful(Guid.NewGuid());

        t.MarkReversed("customer dispute");

        Assert.Equal(TransferStatus.Reversed, t.Status);
    }

    [Fact]
    public void Failed_transfer_cannot_become_successful_and_stays_unchanged()
    {
        var t = New();
        t.MarkFailed("insufficient funds");

        Assert.Throws<InvalidTransferTransitionException>(() => t.MarkSuccessful(Guid.NewGuid()));

        Assert.Equal(TransferStatus.Failed, t.Status);
        Assert.Null(t.LedgerTransactionId);
        Assert.Single(t.History);
    }

    [Fact]
    public void Successful_transfer_cannot_fail()
    {
        var t = New();
        t.MarkSuccessful(Guid.NewGuid());

        Assert.Throws<InvalidTransferTransitionException>(() => t.MarkFailed("too late"));
    }

    [Fact]
    public void Initiated_transfer_cannot_be_reversed()
    {
        Assert.Throws<InvalidTransferTransitionException>(() => New().MarkReversed("nothing to reverse"));
    }

    [Fact]
    public void Pending_cannot_move_to_pending_again()
    {
        var t = New();
        t.MarkPending();

        Assert.Throws<InvalidTransferTransitionException>(() => t.MarkPending());
    }
}