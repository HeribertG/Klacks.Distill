// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One refresh: the kind, and the tokens when it worked.
/// </summary>
public sealed class MicrosoftTokenRefreshResult
{
    private MicrosoftTokenRefreshResult(MicrosoftTokenRefreshKind kind, MicrosoftTokens? tokens)
    {
        Kind = kind;
        Tokens = tokens;
    }

    public MicrosoftTokenRefreshKind Kind { get; }

    public MicrosoftTokens? Tokens { get; }

    public static MicrosoftTokenRefreshResult Refreshed(MicrosoftTokens tokens) => new(MicrosoftTokenRefreshKind.Refreshed, tokens);

    public static MicrosoftTokenRefreshResult Of(MicrosoftTokenRefreshKind kind) => new(kind, null);
}
