// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for one page of the failed messages.
/// </summary>
/// <param name="Paging">The page</param>
public sealed record ListFailedMessagesQuery(PageRequest Paging) : IRequest<PagedList<FailedMessageItem>>;
