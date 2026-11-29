// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A line handler that records every message it was given (all of them, duplicates kept) and answers with <see cref="Outcome"/>,
/// optionally after <see cref="Gate"/> opens (to hold a line in flight). It records every deletion and fails it with
/// <see cref="RevokedFailure"/> when one is set; with <see cref="RevokedHangs"/> a deletion waits until its token is cancelled
/// (<see cref="RevokedEntered"/> says it began), like a database that does not answer.
/// </summary>
internal sealed class RecordingIntakeHandler : IHelperLineHandler
{
    private readonly Lock _gate = new();
    private readonly List<LinkedDeviceMessage> _messages = [];
    private readonly List<string> _revoked = [];

    internal Func<LinkedDeviceMessage, LinkedDeviceIntakeOutcome> Outcome { get; set; } = _ => LinkedDeviceIntakeOutcome.Stored;

    internal TaskCompletionSource? Gate { get; set; }

    internal Exception? RevokedFailure { get; set; }

    internal bool RevokedHangs { get; set; }

    internal TaskCompletionSource RevokedEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal IReadOnlyList<LinkedDeviceMessage> Messages
    {
        get
        {
            lock (_gate)
            {
                return [.. _messages];
            }
        }
    }

    internal IReadOnlyList<string> Revoked
    {
        get
        {
            lock (_gate)
            {
                return [.. _revoked];
            }
        }
    }

    public async Task<LinkedDeviceIntakeOutcome> HandleMessageAsync(
        Guid accountId, HelperNetwork network, LinkedDeviceMessage message, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _messages.Add(message);
        }

        Entered.TrySetResult();
        if (Gate is { } gate)
        {
            await gate.Task;
        }

        return Outcome(message);
    }

    public async Task HandleRevokedAsync(Guid accountId, HelperNetwork network, string externalId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _revoked.Add(externalId);
        }

        RevokedEntered.TrySetResult();
        if (RevokedHangs)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (RevokedFailure is { } failure)
        {
            throw failure;
        }
    }
}
