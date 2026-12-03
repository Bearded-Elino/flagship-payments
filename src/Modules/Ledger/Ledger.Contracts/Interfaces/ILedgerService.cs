using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Contracts.Interfaces
{
    public interface ILedgerService
    {
        Task<TransferResult> PostTransferAsync(PostTransferCommand command, CancellationToken ct = default);
    }

    public sealed record PostTransferCommand(
        Guid FromAccountId, Guid ToAccountId, long Amount, string Currency, string Reference);

    public sealed record TransferResult(Guid TransactionId);

    public sealed class InsufficientFundsException(Guid accountId)
        : Exception($"Account {accountId} has insufficient funds.");

    public sealed class DuplicateReferenceException(string reference)
        : Exception($"A transaction with reference '{reference}' already exists.");

    public sealed class AccountNotFoundException(Guid accountId)
        : Exception($"Account {accountId} was not found.");
}
