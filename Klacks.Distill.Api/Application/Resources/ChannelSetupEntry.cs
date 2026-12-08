// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One kind as the guide shows it. Carries keys, flags and a count only: never an account name, host, user name or secret.
/// </summary>
/// <param name="Kind">The kind</param>
/// <param name="NameKey">UI key of its name</param>
/// <param name="NeedKey">UI key of the line "what you need"</param>
/// <param name="HelpKey">UI key of the help text</param>
/// <param name="Available">Whether it can be connected here</param>
/// <param name="Reason">Why not; null when available</param>
/// <param name="LimitKey">UI key of a limitation; null when none</param>
/// <param name="Accounts">How many accounts of the kind exist</param>
/// <param name="Chosen">Chosen in the guide</param>
/// <param name="Skipped">Skipped by the owner</param>
/// <param name="Done">An account of the kind was created since it was chosen</param>
/// <param name="Installable">Distill can install the missing helper of the kind itself (Signal)</param>
/// <param name="UpdateAvailable">An older installed helper of the kind is there; installing replaces it</param>
public sealed record ChannelSetupEntry(
    SourceKind Kind,
    string NameKey,
    string NeedKey,
    string HelpKey,
    bool Available,
    ChannelUnavailableReason? Reason,
    string? LimitKey,
    int Accounts,
    bool Chosen,
    bool Skipped,
    bool Done,
    bool Installable = false,
    bool UpdateAvailable = false);
