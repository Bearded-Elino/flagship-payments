using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Payments.Core.Enums
{
    internal enum TransferStatus
    {
        Initiated,
        Pending,
        Successful,
        Failed,
        Reversed
    }
}
