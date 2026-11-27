// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One provider of the built-in table: its domains (lower case, ASCII) and its IMAP server with implicit TLS.
/// </summary>
/// <param name="Name">Name shown to the user</param>
/// <param name="Domains">Mail domains of the provider, lower case ASCII</param>
/// <param name="ImapHost">IMAP server of the provider</param>
/// <param name="ImapPort">IMAP port with implicit TLS</param>
/// <param name="AppPasswordLikely">True when the provider usually wants an app password instead of the normal password for IMAP</param>
public sealed record KnownMailProvider(string Name, IReadOnlyList<string> Domains, string ImapHost, int ImapPort, bool AppPasswordLikely);
