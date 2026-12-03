using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Core.Domain
{
    internal sealed class LedgerEntry
    {
        private LedgerEntry() { }

        public Guid Id { get; private set; } = Guid.NewGuid();
        public Guid TransactionId { get; private set; }
        public Guid AccountId { get; private set; }
        public long Amount { get; private set; }           // minor units; negative = debit
        public string Currency { get; private set; } = default!;
        public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

        public static LedgerEntry Create(Guid accountId, long amount, string currency)
            => new() { AccountId = accountId, Amount = amount, Currency = currency };
    }
}
