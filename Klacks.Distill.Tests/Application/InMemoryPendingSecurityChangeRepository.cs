// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The announcements of the handler tests. The cancel revokes the restricted sessions of the given session store; passkeys are not
/// kept here (the database test of the repository covers their removal).
/// </summary>
/// <param name="sessions">The sessions the cancel revokes</param>
internal sealed class InMemoryPendingSecurityChangeRepository(InMemoryOwnerSessionRepository sessions) : IPendingSecurityChangeRepository
{
    internal List<PendingSecurityChange> Rows { get; } = [];

    public Task<AnnouncedSecurityChange> AnnounceAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var open = PendingSecurityChange.OpenAt(nowUtc).Compile();
        if (Rows.FirstOrDefault(row => row.Kind == kind && row.TargetId == targetId && open(row)) is { } existing)
        {
            return Task.FromResult(new AnnouncedSecurityChange(existing.EffectiveUtc, false));
        }

        Rows.RemoveAll(row => row.Kind == kind && row.TargetId == targetId);
        var change = new PendingSecurityChange
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Kind = kind,
            TargetId = targetId,
            RequestedUtc = nowUtc,
            EffectiveUtc = nowUtc.AddHours(RecoveryRestrictionDefaults.WaitHours),
        };
        Rows.Add(change);
        return Task.FromResult(new AnnouncedSecurityChange(change.EffectiveUtc, true));
    }

    public Task<bool> IsReleasedAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Any(row => row.Kind == kind && row.TargetId == targetId && row.IsReleasedAt(nowUtc)));

    public Task<bool> ConsumeAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row => row.Kind == kind && row.TargetId == targetId && row.IsReleasedAt(nowUtc)) > 0);

    public Task<IReadOnlyList<PendingSecurityChange>> ListOpenAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var open = PendingSecurityChange.OpenAt(nowUtc).Compile();
        return Task.FromResult<IReadOnlyList<PendingSecurityChange>>(Rows.Where(open).OrderBy(row => row.EffectiveUtc).ToList());
    }

    public Task<int> CancelAllAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var changes = Rows.Count;
        Rows.Clear();
        var restricted = sessions.Rows.Where(row => row.RecoveryRestricted && row.IsActiveAt(nowUtc)).ToList();
        foreach (var session in restricted)
        {
            session.RevokedUtc = nowUtc;
        }

        return Task.FromResult(changes + restricted.Count);
    }
}
