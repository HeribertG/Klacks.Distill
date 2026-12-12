// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The recognised text after its improvement.
/// </summary>
/// <param name="Text">The text for the input field</param>
/// <param name="BeforeCleanup">The text before the cleanup (after the name list) when the cleanup changed it; null otherwise</param>
public sealed record RefinedTranscript(string Text, string? BeforeCleanup)
{
    public override string ToString() => nameof(RefinedTranscript);
}
