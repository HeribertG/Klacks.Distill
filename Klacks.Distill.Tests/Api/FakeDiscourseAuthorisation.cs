// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Discourse authorisation: answers <see cref="StartResult"/> and <see cref="PollOutcome"/>, records what it was
/// asked and which attempts were completed or cancelled. Never contacts a forum. Safe for parallel callers.
/// </summary>
internal sealed class FakeDiscourseAuthorisation : IDiscourseAuthorisation
{
    internal static readonly Guid AttemptId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private readonly Lock _gate = new();
    private readonly List<(string Host, DiscourseAuthorisationOptions Options, Guid? RenewAccountId, string? ClientId)> _starts = [];
    private readonly List<Guid> _completed = [];
    private readonly List<Guid> _cancelled = [];

    private static readonly DiscourseAuthorisationStart DefaultStart = new(
        StartDiscourseAuthorisationResult.Started, AttemptId, "ABCD-2345", "https://forum.example/user-api-key/activate?request=abc12345", 600, 5);

    internal DiscourseAuthorisationStart StartResult { get; set; } = DefaultStart;

    internal void Reset()
    {
        lock (_gate)
        {
            _starts.Clear();
            _completed.Clear();
            _cancelled.Clear();
        }

        StartResult = DefaultStart;
        PollOutcome = null;
        CompleteResult = true;
    }

    internal DiscoursePollOutcome? PollOutcome { get; set; }

    internal bool CompleteResult { get; set; } = true;

    internal IReadOnlyList<(string Host, DiscourseAuthorisationOptions Options, Guid? RenewAccountId, string? ClientId)> Starts
    {
        get
        {
            lock (_gate)
            {
                return [.. _starts];
            }
        }
    }

    internal IReadOnlyList<Guid> Completed
    {
        get
        {
            lock (_gate)
            {
                return [.. _completed];
            }
        }
    }

    internal IReadOnlyList<Guid> Cancelled
    {
        get
        {
            lock (_gate)
            {
                return [.. _cancelled];
            }
        }
    }

    public Task<DiscourseAuthorisationStart> StartAsync(
        string host, DiscourseAuthorisationOptions options, Guid? renewAccountId, string? clientId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _starts.Add((host, options, renewAccountId, clientId));
        }

        return Task.FromResult(StartResult);
    }

    public Task<DiscoursePollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(PollOutcome);

    public bool Complete(Guid attemptId)
    {
        lock (_gate)
        {
            _completed.Add(attemptId);
        }

        return CompleteResult;
    }

    public void Cancel(Guid attemptId)
    {
        lock (_gate)
        {
            _cancelled.Add(attemptId);
        }
    }
}
