using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Contracts.Interfaces
{
    public interface ILedgerService
    {
        Task<TransferResult> PostTransferAsync(PostTransferCommand command, CancellationToken ct = default);
        Task<AccountInfo> CreateAccountAsync(CreateAccountCommand command, CancellationToken ct = default);
        Task<AccountBalance> GetBalanceAsync(Guid accountId, CancellationToken ct = default);
        Task<Guid?> FindTransactionByReferenceAsync(string reference, CancellationToken ct = default);
    }

    public sealed record PostTransferCommand(Guid FromAccountId, Guid ToAccountId, long Amount, string Currency, string Reference);

    public sealed record TransferResult(Guid TransactionId);

    public sealed class InsufficientFundsException(Guid accountId) : Exception($"Account {accountId} has insufficient funds.");

    public sealed class DuplicateReferenceException(string reference) : Exception($"A transaction with reference '{reference}' already exists.");

    public sealed class AccountNotFoundException(Guid accountId) : Exception($"Account {accountId} was not found.");

    public sealed record CreateAccountCommand(string OwnerRef, string Currency, bool IsSystem = false);

    public sealed record AccountInfo(Guid AccountId, string OwnerRef, string Currency);

    public sealed record AccountBalance(Guid AccountId, string Currency, long Balance);
    public sealed class CurrencyMismatchException(Guid accountId, string expected): Exception($"Account {accountId} does not hold currency {expected}.");
}
