using Ledger.Contracts.Interfaces;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Infrastructure.Modules
{
    public static class LedgerModule
    {
        public static IServiceCollection AddLedgerModule(this IServiceCollection services, string connectionString)
        {
            services.AddDbContext<LedgerDbContext>(o => o.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", "ledger")));
            services.AddScoped<ILedgerService, LedgerService>();
            return services;
        }
    }
}