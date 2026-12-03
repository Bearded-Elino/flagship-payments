using Ledger.Contracts;
using Ledger.Contracts.Interfaces;
using Ledger.Core;
using Ledger.Core.Domain;
using Ledger.Infrastructure;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Modules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ledger.Tests;

internal static class LedgerTestHost
{
    private static readonly Lazy<Task<ServiceProvider>> Instance = new(CreateAsync);

    public static Task<ServiceProvider> GetAsync() => Instance.Value;

    private static async Task<ServiceProvider> CreateAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("FLAGSHIP_TEST_DB")
            ?? "Host=localhost;Port=5432;Database=flagship_test;Username=flagship;Password=flagship_dev";

        var services = new ServiceCollection();
        services.AddLedgerModule(connectionString);
        var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.MigrateAsync();
        return provider;
    }

    public static async Task<Guid> CreateAccountAsync(IServiceProvider provider, bool allowNegative = false)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var account = Account.Open("test", "NGN", allowNegative);
        db.Accounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    // Funds through the ledger itself (from a system account), so entries and balance stay consistent.
    public static async Task<Guid> CreateFundedAccountAsync(IServiceProvider provider, long amount)
    {
        var source = await CreateAccountAsync(provider, allowNegative: true);
        var target = await CreateAccountAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerService>();
        await ledger.PostTransferAsync(
            new PostTransferCommand(source, target, amount, "NGN", $"fund-{Guid.NewGuid()}"));
        return target;
    }

    // The cached balance and the sum of the account's entries. They must always agree.
    public static async Task<(long Balance, long EntriesSum)> GetStateAsync(IServiceProvider provider, Guid accountId)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var balance = await db.Accounts.Where(a => a.Id == accountId).Select(a => a.Balance).SingleAsync();
        var sum = await db.Entries.Where(e => e.AccountId == accountId).SumAsync(e => e.Amount);
        return (balance, sum);
    }
}