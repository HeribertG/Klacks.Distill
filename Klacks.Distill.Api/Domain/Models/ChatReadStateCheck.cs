// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a chat source said about the read state and the answered flag of checked notes (feature F37). A note without an entry keeps
/// what is stored: a chat source only ever says read or unread (never gone or deleted), and only ever says answered (true), never
/// "not answered", since a missing reply in the part Distill looked at proves nothing.
/// </summary>
/// <param name="ReadStates">Per external id read or unread</param>
/// <param name="Answered">The external ids the owner answered in the source</param>
/// <param name="SignInRequired">True when the source refused the stored secret during the check; nothing else counts then</param>
public sealed record ChatReadStateCheck(
    IReadOnlyDictionary<string, SourceReadState> ReadStates, IReadOnlySet<string> Answered, bool SignInRequired = false)
{
    public static ChatReadStateCheck Empty { get; } =
        new(new Dictionary<string, SourceReadState>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

    public static ChatReadStateCheck RefusedSignIn { get; } = Empty with { SignInRequired = true };
}
