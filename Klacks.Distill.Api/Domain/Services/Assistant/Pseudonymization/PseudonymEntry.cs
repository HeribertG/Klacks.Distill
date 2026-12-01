// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// One name of the masking dictionary: the surface exactly as stored (the spelling a token restores to) and the words that are a
/// name part of this name only, by their position in the name (1 is the first word). A name that two entries share in part, or a
/// handle or host, has no parts. The string form never prints a value.
/// </summary>
/// <param name="surface">The name as stored</param>
/// <param name="parts">Name parts of this name alone: word number to the word as stored</param>
public sealed class PseudonymEntry(string surface, IReadOnlyDictionary<int, string> parts)
{
    public string Surface { get; } = surface;

    public IReadOnlyDictionary<int, string> Parts { get; } = parts;

    public override string ToString() => nameof(PseudonymEntry);
}
