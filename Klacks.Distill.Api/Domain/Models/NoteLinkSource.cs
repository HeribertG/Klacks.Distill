// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What Distill stored itself about one message and its account, from which an open link may be built: never message content.
/// </summary>
/// <param name="Kind">Source kind of the account</param>
/// <param name="WorkspaceUrl">Stored workspace base URL (Slack), validated again by the builder, or null</param>
/// <param name="ExternalId">The external id of the message reference</param>
/// <param name="ThreadTs">Parent timestamp of a thread message, or null</param>
public sealed record NoteLinkSource(SourceKind Kind, string? WorkspaceUrl, string ExternalId, string? ThreadTs);
