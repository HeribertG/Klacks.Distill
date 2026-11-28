// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The webmail start page of one mail domain on one IMAP server; both must match the account for the page to be offered.
/// </summary>
/// <param name="Domain">Address domain, lower case ASCII</param>
/// <param name="ImapHost">The provider's IMAP server, as in the provider table</param>
/// <param name="Url">The https start page of the provider's webmail</param>
public sealed record KnownWebmail(string Domain, string ImapHost, string Url);
