using Ledger.Contracts.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payments.Contracts;
using Payments.Contracts.Interfaces;
using Payments.Core.Domain;
using Payments.Infrastructure.Data;
using Payments.Infrastructure.Modules;

namespace Payments.Tests;

internal sealed class PaymentsTestHost
{
    private static readonly Lazy<Task> Migrated = new(MigrateAsync);

    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("FLAGSHIP_TEST_DB")
        ?? "Host=localhost;Port=5432;Database=flagship_test;Username=flagship;Password=flagship_dev";

    public FakeLedger Ledger { get; } = new();
    public ServiceProvider Provider { get; }

    private PaymentsTestHost()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ILedgerService>(Ledger);
        services.AddPaymentsModule(ConnectionString);
        Provider = services.BuildServiceProvider();
    }

    public static async Task<PaymentsTestHost> CreateAsync()
    {
        await Migrated.Value;
        return new PaymentsTestHost();
    }

    private static async Task MigrateAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPaymentsModule(ConnectionString);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();
    }

    public async Task<CreateTransferResult> CreateAsync(CreateTransferCommand cmd)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentsService>().CreateTransferAsync(cmd);
    }

    public async Task<int> RecoverAsync(TimeSpan olderThan)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentsService>()
            .RecoverStuckTransfersAsync(olderThan);
    }

    public async Task<TransferView> GetAsync(Guid id)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentsService>().GetTransferAsync(id);
    }

    public async Task<Transfer> LoadByKeyAsync(string key)
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        return await db.Transfers.AsNoTracking().Include(t => t.History).SingleAsync(t => t.IdempotencyKey == key);
    }

    public async Task<int> CountByKeyAsync(string key)
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        return await db.Transfers.CountAsync(t => t.IdempotencyKey == key);
    }
}