// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for one page of the bulk messages.
/// </summary>
/// <param name="Filter">The waiting-only switch, the search text and the page</param>
public sealed record ListBulkMessagesQuery(BulkListFilter Filter) : IRequest<PagedList<BulkMessageItem>>;
