// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The structural AI exclusion: every component that sends message content to a model calls <see cref="EnsureAllowed"/> as its first
/// statement, with the reference and the account it was given explicitly. It throws <see cref="AiExcludedMessageException"/> when the
/// reference is excluded from AI, belongs to another account, or the account's effective mode (<see cref="SourceProcessingRules"/>)
/// is not Distill. <see cref="IsAllowed"/> is the same rule as a question, for a caller that must decide before it hands anything on.
/// </summary>
public static class AiExclusionGuard
{
    public static bool IsAllowed(SourceAccount account, MessageRef messageRef) =>
        !messageRef.ExcludedFromAi
        && messageRef.SourceAccountId == account.Id
        && SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.Distill;

    public static void EnsureAllowed(SourceAccount account, MessageRef messageRef)
    {
        if (!IsAllowed(account, messageRef))
        {
            throw new AiExcludedMessageException(messageRef.Id);
        }
    }
}
