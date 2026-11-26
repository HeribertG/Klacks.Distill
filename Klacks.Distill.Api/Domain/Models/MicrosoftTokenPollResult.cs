// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One poll of a device code sign-in: the kind, and the tokens when it succeeded.
/// </summary>
public sealed class MicrosoftTokenPollResult
{
    private MicrosoftTokenPollResult(MicrosoftTokenPollKind kind, MicrosoftTokens? tokens)
    {
        Kind = kind;
        Tokens = tokens;
    }

    public MicrosoftTokenPollKind Kind { get; }

    public MicrosoftTokens? Tokens { get; }

    public static MicrosoftTokenPollResult Succeeded(MicrosoftTokens tokens) => new(MicrosoftTokenPollKind.Succeeded, tokens);

    public static MicrosoftTokenPollResult Of(MicrosoftTokenPollKind kind) => new(kind, null);
}
