// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists the open announcements of the recovery way, says whether the asking session is restricted, and names what the sign-in of that
/// session cancelled (F47).
/// </summary>
/// <param name="SessionId">The session of the request</param>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
public sealed record ListPendingSecurityChangesQuery(Guid SessionId, bool RecoveryRestricted) : IRequest<PendingSecurityChangesResponse>;
