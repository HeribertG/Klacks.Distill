// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The first passkey of the setup in the internet mode, chosen instead of the authenticator app. The string form names the type only, so a
/// log line never shows the ceremony id or the label.
/// </summary>
/// <param name="CeremonyId">The ceremony id from the HttpOnly cookie; null when the request carried none</param>
/// <param name="Label">The owner's own name for the passkey</param>
/// <param name="Credential">The browser's answer to the registration</param>
public sealed record SetupPasskeyAnswer(string? CeremonyId, string? Label, JsonElement Credential)
{
    public override string ToString() => nameof(SetupPasskeyAnswer);
}
