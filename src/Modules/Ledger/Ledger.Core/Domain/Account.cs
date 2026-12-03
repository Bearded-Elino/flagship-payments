using Ledger.Contracts.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Ledger.Core.Domain
{
    internal sealed class Account
    {
        private Account() { }

        public Guid Id { get; private set; } = Guid.NewGuid();
        public string OwnerRef { get; private set; } = default!;
        public string Currency { get; private set; } = default!;
        public bool AllowNegative { get; private set; }   // true for system accounts (fees, settlement)
        public long Balance { get; private set; }          // cached; entries are the source of truth

        public static Account Open(string ownerRef, string currency, bool allowNegative = false)
            => new() { OwnerRef = ownerRef, Currency = currency, AllowNegative = allowNegative };

        public void Apply(long amount)
        {
            if (!AllowNegative && Balance + amount < 0)
                throw new InsufficientFundsException(Id);
            Balance += amount;
        }
    }
}
