// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the open announcements of the recovery way, the soonest first; only a passkey removal names its passkey. Adds what the sign-in of
/// the asking session cancelled, until the owner confirms it (F47).
/// </summary>
/// <param name="pending">Reads the announcements</param>
/// <param name="notices">Reads the notices of the asking session</param>
/// <param name="time">The moment the state is taken at</param>
public sealed class ListPendingSecurityChangesQueryHandler(
    IPendingSecurityChangeRepository pending, ISignInCancelNoticeRepository notices, TimeProvider time)
    : IRequestHandler<ListPendingSecurityChangesQuery, PendingSecurityChangesResponse>
{
    public async Task<PendingSecurityChangesResponse> Handle(ListPendingSecurityChangesQuery request, CancellationToken cancellationToken)
    {
        var open = await pending.ListOpenAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        var cancelled = await notices.ListAsync(request.SessionId, cancellationToken);
        return new PendingSecurityChangesResponse(
            request.RecoveryRestricted,
            open.Select(change => new PendingSecurityChangeResource(
                    change.Kind, change.TargetId == Guid.Empty ? null : change.TargetId, change.RequestedUtc, change.EffectiveUtc))
                .ToList(),
            cancelled.Select(notice => new SignInCancelNoticeResource(notice.Kind, notice.RequestedUtc, notice.EffectiveUtc, notice.CancelledUtc))
                .ToList());
    }
}
