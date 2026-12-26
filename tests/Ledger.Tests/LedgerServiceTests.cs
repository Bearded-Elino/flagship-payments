using Ledger.Contracts;
using Ledger.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Ledger.Tests;

public class LedgerServiceTests
{
    [Fact]
    public async Task Transfer_moves_money_and_duplicate_reference_is_rejected()
    {
        var p = await LedgerTestHost.GetAsync();
        var from = await LedgerTestHost.CreateFundedAccountAsync(p, 1_000);
        var to = await LedgerTestHost.CreateAccountAsync(p);
        var cmd = new PostTransferCommand(from, to, 300, "NGN", $"ref-{Guid.NewGuid()}");

        await using (var scope = p.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ILedgerService>().PostTransferAsync(cmd);

        await using (var scope = p.CreateAsyncScope())
            await Assert.ThrowsAsync<DuplicateReferenceException>(() =>
                scope.ServiceProvider.GetRequiredService<ILedgerService>().PostTransferAsync(cmd));

        // The rejected duplicate must not have moved any money.
        Assert.Equal((700L, 700L), await LedgerTestHost.GetStateAsync(p, from));
        Assert.Equal((300L, 300L), await LedgerTestHost.GetStateAsync(p, to));
    }

    [Fact]
    public async Task Fifty_parallel_transfers_never_overdraw_the_account()
    {
        var p = await LedgerTestHost.GetAsync();
        var from = await LedgerTestHost.CreateFundedAccountAsync(p, 1_000);
        var to = await LedgerTestHost.CreateAccountAsync(p);
        var start = new TaskCompletionSource();

        var tasks = Enumerable.Range(0, 50).Select(_ => Task.Run(async () =>
        {
            await start.Task;   // release all 50 at the same moment
            await using var scope = p.CreateAsyncScope();
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();
            try
            {
                await ledger.PostTransferAsync(
                    new PostTransferCommand(from, to, 100, "NGN", $"ref-{Guid.NewGuid()}"));
                return true;
            }
            catch (InsufficientFundsException)
            {
                return false;
            }
        })).ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(10, results.Count(r => r));    // 1,000 / 100 = exactly 10 can succeed
        Assert.Equal(40, results.Count(r => !r));
        Assert.Equal((0L, 0L), await LedgerTestHost.GetStateAsync(p, from));
        Assert.Equal((1_000L, 1_000L), await LedgerTestHost.GetStateAsync(p, to));
    }

    [Fact]
    public async Task Opposite_direction_transfers_do_not_deadlock()
    {
        var p = await LedgerTestHost.GetAsync();
        var a = await LedgerTestHost.CreateFundedAccountAsync(p, 10_000);
        var b = await LedgerTestHost.CreateFundedAccountAsync(p, 10_000);
        var start = new TaskCompletionSource();

        Task Send(Guid from, Guid to) => Task.Run(async () =>
        {
            await start.Task;
            await using var scope = p.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ILedgerService>().PostTransferAsync(
                new PostTransferCommand(from, to, 10, "NGN", $"ref-{Guid.NewGuid()}"));
        });

        var tasks = Enumerable.Range(0, 25).SelectMany(_ => new[] { Send(a, b), Send(b, a) }).ToList();

        start.SetResult();
        await Task.WhenAll(tasks);   // any deadlock would surface as an exception here

        Assert.Equal((10_000L, 10_000L), await LedgerTestHost.GetStateAsync(p, a));
        Assert.Equal((10_000L, 10_000L), await LedgerTestHost.GetStateAsync(p, b));
    }

    [Fact]
    public async Task Created_account_starts_with_zero_balance_and_normalised_currency()
    {
        var p = await LedgerTestHost.GetAsync();
        await using var scope = p.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();

        var account = await ledger.CreateAccountAsync(new CreateAccountCommand("owner-1", "ngn"));
        var balance = await ledger.GetBalanceAsync(account.AccountId);

        Assert.Equal("NGN", balance.Currency);
        Assert.Equal(0, balance.Balance);
    }

    [Fact]
    public async Task Balance_of_unknown_account_throws()
    {
        var p = await LedgerTestHost.GetAsync();
        await using var scope = p.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();

        await Assert.ThrowsAsync<AccountNotFoundException>(() => ledger.GetBalanceAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Account_with_invalid_currency_is_rejected()
    {
        var p = await LedgerTestHost.GetAsync();
        await using var scope = p.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            ledger.CreateAccountAsync(new CreateAccountCommand("owner-2", "NAIRA")));
    }

    [Fact]
    public async Task Transaction_can_be_found_by_reference()
    {
        var p = await LedgerTestHost.GetAsync();
        var from = await LedgerTestHost.CreateFundedAccountAsync(p, 1_000);
        var to = await LedgerTestHost.CreateAccountAsync(p);
        var reference = $"ref-{Guid.NewGuid()}";

        await using var scope = p.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();
        var posted = await ledger.PostTransferAsync(new PostTransferCommand(from, to, 100, "NGN", reference));

        Assert.Equal(posted.TransactionId, await ledger.FindTransactionByReferenceAsync(reference));
        Assert.Null(await ledger.FindTransactionByReferenceAsync("does-not-exist"));
    }

    [Fact]
    public async Task Transfer_between_different_currencies_is_rejected()
    {
        var p = await LedgerTestHost.GetAsync();
        var from = await LedgerTestHost.CreateFundedAccountAsync(p, 1_000);
        await using var scope = p.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();
        var usd = await ledger.CreateAccountAsync(new CreateAccountCommand("usd-owner", "USD"));

        await Assert.ThrowsAsync<CurrencyMismatchException>(() => ledger.PostTransferAsync(
            new PostTransferCommand(from, usd.AccountId, 100, "NGN", $"ref-{Guid.NewGuid()}")));
    }
}