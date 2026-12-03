// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Misskey token probe: answers <see cref="Probe"/> and <see cref="ChatWorks"/> and records the hosts and tokens
/// it was asked about. Never contacts a server. Safe for parallel callers.
/// </summary>
internal sealed class FakeMisskeyTokenProbe : IMisskeyTokenProbe
{
    private readonly Lock _gate = new();
    private readonly List<(Guid AccountId, string Host, string Token)> _probes = [];
    private readonly List<(Guid AccountId, string Host, string Token)> _chatProbes = [];

    internal MisskeyTokenProbeAnswer Probe { get; set; } = new(MisskeyTokenProbeResult.Ok);

    internal bool ChatWorks { get; set; } = true;

    internal IReadOnlyList<(Guid AccountId, string Host, string Token)> Probes
    {
        get
        {
            lock (_gate)
            {
                return [.. _probes];
            }
        }
    }

    internal IReadOnlyList<(Guid AccountId, string Host, string Token)> ChatProbes
    {
        get
        {
            lock (_gate)
            {
                return [.. _chatProbes];
            }
        }
    }

    public Task<MisskeyTokenProbeAnswer> ProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _probes.Add((accountId, host, token));
        }

        return Task.FromResult(Probe);
    }

    public Task<bool> ChatProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _chatProbes.Add((accountId, host, token));
        }

        return Task.FromResult(ChatWorks);
    }
}
