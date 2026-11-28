// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for Microsoft: returns the configured device code (for the mailbox and for the open links), the queued poll answers
/// (pending when the queue is empty) and the configured mailbox and Graph refresh answers, and records what it was asked.
/// </summary>
internal sealed class FakeMicrosoftTokenClient : IMicrosoftTokenClient
{
    private readonly Lock _pollGate = new();

    internal MicrosoftDeviceCode? DeviceCode { get; set; }

    internal Queue<MicrosoftTokenPollResult> PollResults { get; } = new();

    internal MicrosoftTokenRefreshResult RefreshResult { get; set; } = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);

    internal int StartCount { get; private set; }

    internal List<string> PolledDeviceCodes { get; } = [];

    internal List<string> RefreshedTokens { get; } = [];

    internal MicrosoftTokenRefreshResult GraphRefreshResult { get; set; } = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);

    internal int OpenLinkStartCount { get; private set; }

    internal List<string> GraphRefreshedTokens { get; } = [];

    public Task<MicrosoftDeviceCodeStart> StartDeviceCodeAsync(CancellationToken cancellationToken)
    {
        StartCount++;
        return Task.FromResult(DeviceCode is null
            ? MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable)
            : MicrosoftDeviceCodeStart.Started(DeviceCode));
    }

    public Task<MicrosoftTokenPollResult> PollDeviceCodeAsync(string deviceCode, CancellationToken cancellationToken)
    {
        lock (_pollGate)
        {
            PolledDeviceCodes.Add(deviceCode);
            return Task.FromResult(
                PollResults.Count > 0 ? PollResults.Dequeue() : MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Pending));
        }
    }

    public Task<MicrosoftTokenRefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        RefreshedTokens.Add(refreshToken);
        return Task.FromResult(RefreshResult);
    }

    public Task<MicrosoftDeviceCodeStart> StartOpenLinkDeviceCodeAsync(CancellationToken cancellationToken)
    {
        OpenLinkStartCount++;
        return Task.FromResult(DeviceCode is null
            ? MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable)
            : MicrosoftDeviceCodeStart.Started(DeviceCode));
    }

    public Task<MicrosoftTokenRefreshResult> RefreshForGraphAsync(string refreshToken, CancellationToken cancellationToken)
    {
        GraphRefreshedTokens.Add(refreshToken);
        return Task.FromResult(GraphRefreshResult);
    }
}
