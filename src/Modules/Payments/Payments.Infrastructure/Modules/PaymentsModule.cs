using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payments.Contracts;
using Payments.Contracts.Interfaces;
using Payments.Infrastructure.Data;
using Payments.Infrastructure.Services;
using Payments.Infrastructure.Workers;

namespace Payments.Infrastructure.Modules;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PaymentDbContext>(o => o.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", "payments")));
        services.AddScoped<IPaymentsService, PaymentsService>();
        services.AddHostedService<TransferRecoveryWorker>();
        return services;
    }
}