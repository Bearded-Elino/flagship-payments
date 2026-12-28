using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Domain;

namespace Payments.Infrastructure.Data;

internal sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<TransferStatusChange> StatusChanges => Set<TransferStatusChange>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("payments");

        b.Entity<Transfer>(e =>
        {
            e.ToTable("transfers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();          // <-- NEW
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.FailureReason).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.Property(x => x.Version).HasColumnName("xmin").HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();          // the idempotency guarantee
            e.HasIndex(x => new { x.Status, x.UpdatedAt });        // for finding stuck transfers
            e.HasMany(x => x.History).WithOne().HasForeignKey(x => x.TransferId);
            e.Navigation(x => x.History).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        b.Entity<TransferStatusChange>(e =>
        {
            e.ToTable("transfer_status_history");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();          // <-- NEW
            e.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Reason).HasMaxLength(500);
        });
    }
}