using Ledger.Core.Domain;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Infrastructure.Data
{
    internal sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
    {
        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<LedgerTransaction> Transactions => Set<LedgerTransaction>();
        public DbSet<LedgerEntry> Entries => Set<LedgerEntry>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.HasDefaultSchema("ledger");

            b.Entity<Account>(e =>
            {
                e.ToTable("accounts");
                e.HasKey(x => x.Id);
                e.Property(x => x.Currency).HasMaxLength(3);
            });

            b.Entity<LedgerTransaction>(e =>
            {
                e.ToTable("transactions");
                e.HasKey(x => x.Id);
                e.Property(x => x.Reference).HasMaxLength(100);
                e.HasIndex(x => x.Reference).IsUnique();   // foundation for idempotency
                e.HasMany(x => x.Entries).WithOne().HasForeignKey(x => x.TransactionId);
                e.Navigation(x => x.Entries).UsePropertyAccessMode(PropertyAccessMode.Field);
            });

            b.Entity<LedgerEntry>(e =>
            {
                e.ToTable("entries");
                e.HasKey(x => x.Id);
                e.Property(x => x.Currency).HasMaxLength(3);
                e.HasIndex(x => x.AccountId);
            });
        }
    }
}
