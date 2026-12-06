// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One passkey as the security page shows it. Never the credential id or the public key.
/// </summary>
/// <param name="Id">The row id (rename, remove)</param>
/// <param name="Label">The owner's own name for it</param>
/// <param name="CreatedUtc">When it was added</param>
/// <param name="LastUsedUtc">When it last signed in or confirmed; null when never</param>
/// <param name="UntrustedUntilUtc">Until when a passkey added in a restricted session waits before it counts; null when it counts</param>
public sealed record PasskeyResource(Guid Id, string Label, DateTime CreatedUtc, DateTime? LastUsedUtc, DateTime? UntrustedUntilUtc);
