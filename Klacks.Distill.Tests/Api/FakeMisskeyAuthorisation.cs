// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Misskey authorisation: answers <see cref="StartResult"/> and <see cref="PollOutcome"/>, records what it was
/// asked and which attempts were completed or cancelled. Never contacts a server. Safe for parallel callers.
/// </summary>
internal sealed class FakeMisskeyAuthorisation : IMisskeyAuthorisation
{
    internal static readonly Guid AttemptId = Guid.Parse("66666666-7777-8888-9999-000000000000");

    private static readonly MisskeyAuthorisationStart DefaultStart = new(
        StartMisskeyAuthorisationResult.Started, AttemptId, "https://misskey.example/miauth/0f1e2d3c-aaaa-4bbb-8ccc-123456789abc?name=x&permission=read:notifications,read:chat", 600, 5);

    private readonly Lock _gate = new();
    private readonly List<(string Host, MisskeyAuthorisationOptions Options, Guid? RenewAccountId)> _starts = [];
    private readonly List<Guid> _completed = [];
    private readonly List<Guid> _cancelled = [];

    internal MisskeyAuthorisationStart StartResult { get; set; } = DefaultStart;

    internal MisskeyPollOutcome? PollOutcome { get; set; }

    internal bool CompleteResult { get; set; } = true;

    internal IReadOnlyList<(string Host, MisskeyAuthorisationOptions Options, Guid? RenewAccountId)> Starts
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

    public Task<MisskeyAuthorisationStart> StartAsync(
        string host, MisskeyAuthorisationOptions options, Guid? renewAccountId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _starts.Add((host, options, renewAccountId));
        }

        return Task.FromResult(StartResult);
    }

    public Task<MisskeyPollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken) =>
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
