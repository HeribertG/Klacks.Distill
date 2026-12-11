// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The announcements of the handler tests. An announcement needs an active session in the given store, like the real one. The cancel revokes the restricted sessions of the given session store; passkeys are not
/// kept here (the database test of the repository covers their removal). A reminder marks its stage and adds its row to the given
/// sign-in log together, or, while <see cref="FailReminderWrites"/> is set, throws and changes neither (as the rolled-back transaction).
/// </summary>
/// <param name="sessions">The sessions the cancel revokes</param>
/// <param name="events">The sign-in log the reminders are written to</param>
internal sealed class InMemoryPendingSecurityChangeRepository(
    InMemoryOwnerSessionRepository sessions, InMemorySignInEventRepository? events = null) : IPendingSecurityChangeRepository
{
    internal List<PendingSecurityChange> Rows { get; } = [];

    internal bool FailReminderWrites { get; set; }

    public Task<AnnouncedSecurityChange?> AnnounceAsync(
        SignInEventKind kind, Guid targetId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (!sessions.Rows.Any(row => row.Id == sessionId && row.IsActiveAt(nowUtc)))
        {
            return Task.FromResult<AnnouncedSecurityChange?>(null);
        }

        var open = PendingSecurityChange.OpenAt(nowUtc).Compile();
        if (Rows.FirstOrDefault(row => row.Kind == kind && row.TargetId == targetId && open(row)) is { } existing)
        {
            return Task.FromResult<AnnouncedSecurityChange?>(new AnnouncedSecurityChange(existing.EffectiveUtc, false));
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
        return Task.FromResult<AnnouncedSecurityChange?>(new AnnouncedSecurityChange(change.EffectiveUtc, true));
    }

    public Task<bool> IsReleasedAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Any(row => row.Kind == kind && row.TargetId == targetId && row.IsReleasedAt(nowUtc)));

    public Task<bool> ConsumeAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row => row.Kind == kind && row.TargetId == targetId && row.IsReleasedAt(nowUtc)) > 0);

    public Task<IReadOnlyList<PendingSecurityChange>> ListOpenAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var open = PendingSecurityChange.OpenAt(nowUtc).Compile();
        return Task.FromResult<IReadOnlyList<PendingSecurityChange>>(
            Rows.Where(open).Where(row => row.Kind != SignInEventKind.PasskeyAdded || row.EffectiveUtc > nowUtc).OrderBy(row => row.EffectiveUtc).ToList());
    }

    public Task<IReadOnlyList<PendingSecurityChange>> ListWaitingAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PendingSecurityChange>>(Rows.Where(row => row.EffectiveUtc > nowUtc).OrderBy(row => row.EffectiveUtc).ToList());

    public async Task<bool> RemindAsync(Guid id, short stage, SignInEvent reminder, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (Rows.SingleOrDefault(row => row.Id == id && row.RemindersSent < stage && row.EffectiveUtc > nowUtc) is not { } row)
        {
            return false;
        }

        if (FailReminderWrites)
        {
            throw new InvalidOperationException("The sign-in log is unavailable in this test.");
        }

        if (events is not null)
        {
            await events.AddAsync(reminder, cancellationToken);
        }

        row.RemindersSent = stage;
        return true;
    }

    public Task<int> CancelAllAsync(DateTime nowUtc, Guid? noticeSessionId, CancellationToken cancellationToken)
    {
        var open = PendingSecurityChange.OpenAt(nowUtc).Compile();
        var changes = Rows.Count(row => open(row) && row.Kind != SignInEventKind.PasskeyAdded);
        Rows.Clear();
        var restricted = sessions.Rows.Where(row => row.RecoveryRestricted && row.IsActiveAt(nowUtc)).ToList();
        foreach (var session in restricted)
        {
            session.RevokedUtc = nowUtc;
        }

        return Task.FromResult(changes + restricted.Count);
    }
}
