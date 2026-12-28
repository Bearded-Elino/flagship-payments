using Ledger.Contracts;
using Ledger.Contracts.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Payments.Contracts;
using Payments.Contracts.Interfaces;
using Payments.Core;
using Payments.Core.Domain;
using Payments.Core.Enums;
using Payments.Infrastructure.Data;
using System.Security.Cryptography;
using System.Text;

namespace Payments.Infrastructure.Services;

internal sealed class PaymentsService(
    PaymentDbContext db, ILedgerService ledger, ILogger<PaymentsService> logger) : IPaymentsService
{
    public async Task<CreateTransferResult> CreateTransferAsync(CreateTransferCommand cmd, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cmd.IdempotencyKey);
        if (cmd.IdempotencyKey.Length > 100)
            throw new ArgumentException("Idempotency key is too long (max 100).", nameof(cmd));
        if (cmd.Currency is not { Length: 3 })
            throw new ArgumentException("Currency must be a 3-letter code.", nameof(cmd));

        var hash = HashOf(cmd);

        var existing = await FindByKeyAsync(cmd.IdempotencyKey, ct);
        if (existing is not null) return Replay(existing, hash);

        var transfer = Transfer.Initiate(
            cmd.FromAccountId, cmd.ToAccountId, cmd.Amount, cmd.Currency, cmd.IdempotencyKey, hash);
        db.Transfers.Add(transfer);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            // Another request with the same key won the race between our check and our insert.
            db.ChangeTracker.Clear();
            var winner = await FindByKeyAsync(cmd.IdempotencyKey, ct)
                ?? throw new InvalidOperationException("Idempotency conflict without an existing transfer.");
            return Replay(winner, hash);
        }

        var final = await ProcessAsync(transfer, ct);
        return new CreateTransferResult(ToView(final), IsReplay: false);
    }

    public async Task<TransferView> GetTransferAsync(Guid transferId, CancellationToken ct = default)
    {
        var transfer = await db.Transfers.AsNoTracking().SingleOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new TransferNotFoundException(transferId);
        return ToView(transfer);
    }

    public async Task<int> RecoverStuckTransfersAsync(TimeSpan olderThan, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        var ids = await db.Transfers.AsNoTracking()
            .Where(t => t.Status == TransferStatus.Initiated && t.UpdatedAt < cutoff)
            .OrderBy(t => t.UpdatedAt)
            .Select(t => t.Id)
            .Take(50)
            .ToListAsync(ct);

        foreach (var id in ids)
        {
            try
            {
                db.ChangeTracker.Clear();
                var transfer = await db.Transfers.SingleAsync(t => t.Id == id, ct);
                if (transfer.Status == TransferStatus.Initiated)
                    await ProcessAsync(transfer, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Recovery of transfer {TransferId} failed; will retry later", id);
            }
        }

        db.ChangeTracker.Clear();
        return ids.Count;
    }

    // Moves the money through the Ledger and records the outcome.
    // Safe to run again for the same transfer: the ledger reference is the transfer's own id.
    private async Task<Transfer> ProcessAsync(Transfer transfer, CancellationToken ct)
    {
        var reference = transfer.Id.ToString("N");
        try
        {
            var posted = await ledger.PostTransferAsync(new PostTransferCommand(
                transfer.FromAccountId, transfer.ToAccountId, transfer.Amount, transfer.Currency, reference), ct);
            transfer.MarkSuccessful(posted.TransactionId);
        }
        catch (DuplicateReferenceException)
        {
            // An earlier attempt moved the money but crashed before recording it.
            var ledgerTransactionId = await ledger.FindTransactionByReferenceAsync(reference, ct)
                ?? throw new InvalidOperationException(
                    $"Ledger reported a duplicate for {reference} but has no such transaction.");
            transfer.MarkSuccessful(ledgerTransactionId);
        }
        catch (InsufficientFundsException) { transfer.MarkFailed("Insufficient funds."); }
        catch (AccountNotFoundException) { transfer.MarkFailed("Account not found."); }
        catch (CurrencyMismatchException) { transfer.MarkFailed("Currency mismatch."); }
        // Anything else (timeout, crash, bug) is an UNKNOWN outcome. We do not mark Failed.
        // The exception propagates, the transfer stays Initiated, and recovery retries it.

        try
        {
            await db.SaveChangesAsync(ct);
            return transfer;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else (the recovery job, or a retry) may have finished this transfer first.
            db.ChangeTracker.Clear();
            var current = await db.Transfers.AsNoTracking().SingleAsync(t => t.Id == transfer.Id, ct);
            if (current.Status == TransferStatus.Initiated)
                throw;   // we didn't lose a race, so something is genuinely wrong
            return current;
        }
    }

    private async Task<Transfer?> FindByKeyAsync(string key, CancellationToken ct) =>
        await db.Transfers.AsNoTracking().SingleOrDefaultAsync(t => t.IdempotencyKey == key, ct);

    private static CreateTransferResult Replay(Transfer existing, string hash)
    {
        if (existing.RequestHash != hash)
            throw new IdempotencyKeyReusedException(existing.IdempotencyKey);
        if (existing.Status == TransferStatus.Initiated)
            throw new TransferInProgressException(existing.Id);
        return new CreateTransferResult(ToView(existing), IsReplay: true);
    }

    private static string HashOf(CreateTransferCommand c)
    {
        var canonical = $"{c.FromAccountId:N}|{c.ToAccountId:N}|{c.Amount}|{c.Currency.ToUpperInvariant()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static TransferView ToView(Transfer t) => new(
        t.Id, t.FromAccountId, t.ToAccountId, t.Amount, t.Currency, t.Status.ToString(),
        t.FailureReason, t.LedgerTransactionId, t.CreatedAt, t.UpdatedAt);
}