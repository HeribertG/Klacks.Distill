// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The values the local masking dictionary is built from: distinct sender names and addresses of every reference (also those excluded
/// from AI or of an account in notify-only mode, so such a name typed by the owner is masked too) and the user names and hosts of the
/// accounts, with their display names. The accounts are few and always complete: only the sender lists are capped. The values only
/// replace text on this machine and are never sent to a model. The string form shows the counts only.
/// </summary>
/// <param name="SenderNames">Distinct sender names, newest first</param>
/// <param name="SenderAddresses">Distinct sender addresses, newest first</param>
/// <param name="AccountUserNames">Distinct user names of the accounts</param>
/// <param name="AccountHosts">Distinct hosts of the accounts</param>
/// <param name="AccountDisplayNames">Distinct display names of the accounts</param>
public sealed record AssistantDictionaryValues(
    IReadOnlyList<string> SenderNames,
    IReadOnlyList<string> SenderAddresses,
    IReadOnlyList<string> AccountUserNames,
    IReadOnlyList<string> AccountHosts,
    IReadOnlyList<string> AccountDisplayNames)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(SenderNames)).Append(Assignment).Append(SenderNames.Count).Append(Separator);
        builder.Append(nameof(SenderAddresses)).Append(Assignment).Append(SenderAddresses.Count).Append(Separator);
        builder.Append(nameof(AccountUserNames)).Append(Assignment).Append(AccountUserNames.Count).Append(Separator);
        builder.Append(nameof(AccountHosts)).Append(Assignment).Append(AccountHosts.Count).Append(Separator);
        builder.Append(nameof(AccountDisplayNames)).Append(Assignment).Append(AccountDisplayNames.Count);
        return true;
    }
}
