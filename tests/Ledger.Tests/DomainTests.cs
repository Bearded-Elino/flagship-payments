using Ledger.Contracts;
using Ledger.Contracts.Interfaces;
using Ledger.Core;
using Ledger.Core.Domain;

namespace Ledger.Tests;

public class DomainTests
{
    [Fact]
    public void Unbalanced_entries_are_rejected()
    {
        var entries = new[]
        {
            LedgerEntry.Create(Guid.NewGuid(), -100, "NGN"),
            LedgerEntry.Create(Guid.NewGuid(), 50, "NGN")
        };

        Assert.Throws<InvalidOperationException>(() => LedgerTransaction.Create("ref-1", entries));
    }

    [Fact]
    public void Balanced_entries_are_accepted()
    {
        var entries = new[]
        {
            LedgerEntry.Create(Guid.NewGuid(), -100, "NGN"),
            LedgerEntry.Create(Guid.NewGuid(), 100, "NGN")
        };

        var txn = LedgerTransaction.Create("ref-2", entries);

        Assert.Equal(2, txn.Entries.Count);
    }

    [Fact]
    public void Normal_account_cannot_be_overdrawn()
    {
        var account = Account.Open("owner", "NGN");
        account.Apply(100);

        Assert.Throws<InsufficientFundsException>(() => account.Apply(-101));
        Assert.Equal(100, account.Balance);
    }

    [Fact]
    public void System_account_may_go_negative()
    {
        var account = Account.Open("system", "NGN", allowNegative: true);

        account.Apply(-500);

        Assert.Equal(-500, account.Balance);
    }
}