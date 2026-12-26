using Payments.Core.Enums;

namespace Payments.Core.Domain;

internal sealed class InvalidTransferTransitionException(TransferStatus from, TransferStatus to)
    : InvalidOperationException($"A transfer cannot move from {from} to {to}.");