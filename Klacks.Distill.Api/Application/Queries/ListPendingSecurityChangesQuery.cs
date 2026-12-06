// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists the open announcements of the recovery way and says whether the asking session is restricted.
/// </summary>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
public sealed record ListPendingSecurityChangesQuery(bool RecoveryRestricted) : IRequest<PendingSecurityChangesResponse>;
