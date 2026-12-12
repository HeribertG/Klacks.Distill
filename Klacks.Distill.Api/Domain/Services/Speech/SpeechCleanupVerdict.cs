// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// What the cleanup guard decided.
/// </summary>
/// <param name="Accepted">True when the cleaned text may replace the recognised one</param>
/// <param name="Rule">The rule that refused it (R1 to R6, "empty" or "length"); empty when it was accepted. Never holds text.</param>
public sealed record SpeechCleanupVerdict(bool Accepted, string Rule)
{
    public static SpeechCleanupVerdict Accept { get; } = new(true, string.Empty);

    public static SpeechCleanupVerdict Refuse(string rule) => new(false, rule);
}
