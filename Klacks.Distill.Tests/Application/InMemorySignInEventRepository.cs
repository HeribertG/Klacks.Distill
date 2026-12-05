// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The sign-in log in memory for handler tests: the rows in the order they were written. <see cref="FailWrites"/> makes every write
/// throw, to prove that a failed log write never fails the step it records.
/// </summary>
internal sealed class InMemorySignInEventRepository : ISignInEventRepository
{
    internal List<SignInEvent> Rows { get; } = [];

    internal bool FailWrites { get; set; }

    public Task AddAsync(SignInEvent entry, CancellationToken cancellationToken)
    {
        if (FailWrites)
        {
            throw new InvalidOperationException("The sign-in log is unavailable in this test.");
        }

        Rows.Add(entry);
        return Task.CompletedTask;
    }

    public Task<PagedList<SignInEvent>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var ordered = Rows.OrderByDescending(entry => entry.OccurredUtc).ThenByDescending(entry => entry.Id).ToList();
        return Task.FromResult(new PagedList<SignInEvent>(ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(), ordered.Count, page, pageSize));
    }

    public Task<IReadOnlyList<SignInEvent>> ListAlertsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SignInEvent>>(
            Rows.Where(entry => entry.OccurredUtc >= sinceUtc && SecurityAlertTriggers.IsAlert(entry.Kind, entry.Outcome)).OrderBy(entry => entry.OccurredUtc).ThenBy(entry => entry.Id).ToList());

    public Task<IReadOnlyList<SignInEvent>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SignInEvent>>(Rows.Where(entry => ids.Contains(entry.Id)).ToList());

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(entry => entry.OccurredUtc < cutoffUtc));
}
