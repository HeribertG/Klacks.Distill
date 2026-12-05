// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new label for a passkey.
/// </summary>
/// <param name="Label">The owner's own name for it</param>
public sealed record PasskeyLabelInput(string? Label)
{
    public override string ToString() => nameof(PasskeyLabelInput);
}
