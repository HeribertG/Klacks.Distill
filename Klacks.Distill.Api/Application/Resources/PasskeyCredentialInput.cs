// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The browser's answer to a passkey ceremony, in the JSON form of <c>PublicKeyCredential</c> (id, rawId, type, response with its
/// base64url fields). The ceremony itself is named by the HttpOnly cookie, never by the body.
/// </summary>
/// <param name="Credential">The answer of <c>navigator.credentials.get</c> or <c>create</c></param>
/// <param name="Label">The owner's own name for a new passkey; only for a registration</param>
public sealed record PasskeyCredentialInput(JsonElement Credential, string? Label = null)
{
    public override string ToString() => nameof(PasskeyCredentialInput);
}
