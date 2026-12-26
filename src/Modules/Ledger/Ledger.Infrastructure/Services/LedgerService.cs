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
            if (from.Currency != cmd.Currency) throw new CurrencyMismatchException(from.Id, cmd.Currency);
            if (to.Currency != cmd.Currency) throw new CurrencyMismatchException(to.Id, cmd.Currency);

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

    public async Task<AccountInfo> CreateAccountAsync(CreateAccountCommand cmd, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(cmd.OwnerRef))
                throw new ArgumentException("OwnerRef is required.", nameof(cmd));
            if (cmd.Currency is not { Length: 3 })
                throw new ArgumentException("Currency must be a 3-letter code.", nameof(cmd));

            var account = Account.Open(cmd.OwnerRef.Trim(), cmd.Currency.ToUpperInvariant(), cmd.IsSystem);
            db.Accounts.Add(account);
            await db.SaveChangesAsync(ct);

            return new AccountInfo(account.Id, account.OwnerRef, account.Currency);
        }

        public async Task<AccountBalance> GetBalanceAsync(Guid accountId, CancellationToken ct = default)
        {
            return await db.Accounts
                       .AsNoTracking()
                       .Where(a => a.Id == accountId)
                       .Select(a => new AccountBalance(a.Id, a.Currency, a.Balance))
                       .SingleOrDefaultAsync(ct)
                   ?? throw new AccountNotFoundException(accountId);
        }

        public async Task<Guid?> FindTransactionByReferenceAsync(string reference, CancellationToken ct = default)
        {
            return await db.Transactions
                .AsNoTracking()
                .Where(t => t.Reference == reference)
                .Select(t => (Guid?)t.Id)
                .SingleOrDefaultAsync(ct);
        }
    }
}
