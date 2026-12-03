using Ledger.Contracts.Interfaces;
using Ledger.Core.Domain;
using Ledger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledger.Infrastructure.Services
{
    internal sealed class LedgerService(LedgerDbContext db) : ILedgerService
    {
        public async Task<TransferResult> PostTransferAsync(PostTransferCommand cmd, CancellationToken ct = default)
        {
            if (cmd.Amount <= 0) throw new ArgumentOutOfRangeException(nameof(cmd), "Amount must be positive.");
            if (cmd.FromAccountId == cmd.ToAccountId) throw new ArgumentException("Cannot transfer to the same account.");

            await using var dbTx = await db.Database.BeginTransactionAsync(ct);

            // Lock both account rows in a fixed order (by id) so parallel opposite transfers can't deadlock.
            var accounts = new Dictionary<Guid, Account>();
            foreach (var id in new[] { cmd.FromAccountId, cmd.ToAccountId }.Order())
            {
                accounts[id] = await db.Accounts
                    .FromSqlInterpolated($"""SELECT * FROM ledger.accounts WHERE "Id" = {id} FOR UPDATE""")
                    .SingleOrDefaultAsync(ct) ?? throw new AccountNotFoundException(id);
            }

            var from = accounts[cmd.FromAccountId];
            var to = accounts[cmd.ToAccountId];
            if (from.Currency != cmd.Currency || to.Currency != cmd.Currency)
                throw new InvalidOperationException("Currency mismatch.");

            from.Apply(-cmd.Amount);   // throws InsufficientFundsException if it would overdraw
            to.Apply(cmd.Amount);

            var txn = LedgerTransaction.Create(cmd.Reference,
            [
                LedgerEntry.Create(from.Id, -cmd.Amount, cmd.Currency),
            LedgerEntry.Create(to.Id, cmd.Amount, cmd.Currency)
            ]);
            db.Transactions.Add(txn);

            try
            {
                await db.SaveChangesAsync(ct);
                await dbTx.CommitAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
            {
                throw new DuplicateReferenceException(cmd.Reference);
            }

            return new TransferResult(txn.Id);
        }
    }
}
