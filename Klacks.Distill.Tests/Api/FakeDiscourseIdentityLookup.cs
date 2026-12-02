// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Discourse identity check: answers <see cref="Result"/> and records the hosts and keys it was asked about.
/// Never contacts a forum. Safe for parallel callers.
/// </summary>
internal sealed class FakeDiscourseIdentityLookup : IDiscourseIdentityLookup
{
    internal static readonly DiscourseIdentity DefaultIdentity = new("7", "owner");

    private readonly Lock _gate = new();
    private readonly List<(Guid AccountId, string Host, string Key)> _checks = [];

    internal DiscourseIdentityCheck Result { get; set; } = new(DiscourseIdentityCheckKind.Found, DefaultIdentity);

    internal IReadOnlyList<(Guid AccountId, string Host, string Key)> Checks
    {
        get
        {
            lock (_gate)
            {
                return [.. _checks];
            }
        }
    }

    public Task<DiscourseIdentityCheck> CheckAsync(Guid accountId, string host, string key, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _checks.Add((accountId, host, key));
        }

        return Task.FromResult(Result);
    }
}
