// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The 200 body of the open-link route: the kind of link and the checked address the browser opens. It is built only from stored,
/// validated parts or from a Graph <c>webLink</c> that passed <see cref="Domain.Services.OutlookWebLinkRule"/>.
/// </summary>
/// <param name="LinkKind">Exact message, search, or mailbox start page</param>
/// <param name="Url">The checked https address</param>
public sealed record MailOpenLinkResolved(NoteOpenLinkKind LinkKind, string Url);
