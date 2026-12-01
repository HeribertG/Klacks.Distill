// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for the Mastodon token check: answers <see cref="Result"/> (or <see cref="ResultFor"/> per token) and records the tokens,
/// hosts and account ids it was asked about. Safe for parallel callers.
/// </summary>
internal sealed class FakeMastodonTokenVerifier : IMastodonTokenVerifier
{
    internal static readonly MastodonIdentity DefaultIdentity = new("1001", "owner", "Owner Name");

    private readonly Lock _gate = new();
    private readonly List<string> _tokens = [];
    private readonly List<string> _hosts = [];
    private readonly List<Guid> _accountIds = [];

    internal MastodonTokenCheck Result { get; set; } = MastodonTokenCheck.Valid(DefaultIdentity);

    internal Func<string, MastodonTokenCheck>? ResultFor { get; set; }

    internal IReadOnlyList<string> VerifiedTokens
    {
        get
        {
            lock (_gate)
            {
                return [.. _tokens];
            }
        }
    }

    internal IReadOnlyList<string> Hosts
    {
        get
        {
            lock (_gate)
            {
                return [.. _hosts];
            }
        }
    }

    internal IReadOnlyList<Guid> AccountIds
    {
        get
        {
            lock (_gate)
            {
                return [.. _accountIds];
            }
        }
    }

    public Task<MastodonTokenCheck> VerifyAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _tokens.Add(token);
            _hosts.Add(host);
            _accountIds.Add(accountId);
        }

        return Task.FromResult(ResultFor?.Invoke(token) ?? Result);
    }
}
