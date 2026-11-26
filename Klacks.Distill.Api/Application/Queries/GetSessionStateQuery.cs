// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the session state of the sign-in page.
/// </summary>
/// <param name="IsAuthenticated">True when the request carries a session cookie that passed validation</param>
public sealed record GetSessionStateQuery(bool IsAuthenticated) : IRequest<SessionStateResponse>;
