using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Core.Domain
{
    internal sealed class LedgerTransaction
    {
        private readonly List<LedgerEntry> _entries = new();
        private LedgerTransaction() { }

        public Guid Id { get; private set; } = Guid.NewGuid();
        public string Reference { get; private set; } = default!;
        public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
        public IReadOnlyList<LedgerEntry> Entries => _entries;

        public static LedgerTransaction Create(string reference, IEnumerable<LedgerEntry> entries)
        {
            var list = entries.ToList();
            if (list.Count < 2)
                throw new InvalidOperationException("A transaction needs at least two entries.");
            if (list.Any(e => e.Amount == 0))
                throw new InvalidOperationException("Zero-amount entries are not allowed.");
            if (list.GroupBy(e => e.Currency).Any(g => g.Sum(e => e.Amount) != 0))
                throw new InvalidOperationException("Entries must sum to zero per currency.");

            var txn = new LedgerTransaction { Reference = reference };
            txn._entries.AddRange(list);
            return txn;
        }
    }
}
