// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Vault;

/// <summary>
/// A freshly generated device token: the plain string (shown once, never stored) and the lower-case hex SHA-256 of it that is stored.
/// The string form shows neither.
/// </summary>
/// <param name="PlainKey">The token string, handed to the extension once</param>
/// <param name="Hash">Lower-case hex SHA-256 of the whole token string</param>
public sealed record VaultGeneratedToken(string PlainKey, string Hash)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
