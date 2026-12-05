// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists one page of the sign-in log, the newest first.
/// </summary>
/// <param name="Filter">The page and its size</param>
/// <param name="CurrentSessionId">The session of the request, to mark its rows</param>
public sealed record ListSignInEventsQuery(SignInEventListFilter Filter, Guid CurrentSessionId) : IRequest<PagedList<SignInEventResource>>;
