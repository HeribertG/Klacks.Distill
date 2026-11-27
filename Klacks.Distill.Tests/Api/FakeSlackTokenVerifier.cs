// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Stands in for Slack's token check: answers <see cref="Result"/> (or <see cref="ResultFor"/> per token) and records the tokens and
/// account ids it was asked about. Safe for parallel callers.
/// </summary>
internal sealed class FakeSlackTokenVerifier : ISlackTokenVerifier
{
    internal static readonly SlackIdentity DefaultIdentity =
        new("T0TEAM01", "Example Team", "U0SELF01", "anna", "example.slack.com", "https://example.slack.com/");

    private readonly Lock _gate = new();
    private readonly List<string> _tokens = [];
    private readonly List<Guid> _accountIds = [];

    internal SlackTokenCheck Result { get; set; } = SlackTokenCheck.Valid(DefaultIdentity);

    internal Func<string, SlackTokenCheck>? ResultFor { get; set; }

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

    public Task<SlackTokenCheck> VerifyAsync(Guid accountId, string userToken, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _tokens.Add(userToken);
            _accountIds.Add(accountId);
        }

        return Task.FromResult(ResultFor?.Invoke(userToken) ?? Result);
    }
}
