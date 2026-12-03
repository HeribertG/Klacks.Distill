// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The MCP token store of the pipeline tests, in memory and with the same rules as the database repository: a lookup by hash finds only
/// a token that is active by <see cref="McpAccessToken.ActiveAt"/>, a new token is added only below the limit counted by the same rule,
/// and the last use is written only when it is older than the given moment. <see cref="LastUsedWrites"/> counts the writes that changed
/// the row.
/// </summary>
internal sealed class InMemoryMcpTokenRepository : IMcpTokenRepository
{
    private readonly Lock _gate = new();
    private readonly List<McpAccessToken> _tokens = [];

    internal int LastUsedWrites { get; private set; }

    internal (string PlainKey, McpAccessToken Token) Add(
        DateTime createdUtc, McpMasking masking = McpMasking.Masked, DateTime? revokedUtc = null, DateTime? expiresUtc = null)
    {
        var generated = McpTokenGenerator.Generate();
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = "pipeline test",
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Kind = McpTokenKind.Personal,
            AccessMode = McpAccessMode.Read,
            Masking = masking,
            CreatedUtc = createdUtc,
            ExpiresUtc = expiresUtc ?? createdUtc.AddDays(McpDefaults.PersonalTokenLifetimeDays),
            RevokedUtc = revokedUtc,
        };
        lock (_gate)
        {
            _tokens.Add(token);
        }

        return (generated.PlainKey, token);
    }

    internal DateTime? LastUsedOf(Guid id)
    {
        lock (_gate)
        {
            return _tokens.Single(token => token.Id == id).LastUsedUtc;
        }
    }

    public Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_tokens.Count(McpAccessToken.ActiveAt(nowUtc).Compile()) >= maxActive)
            {
                return Task.FromResult(false);
            }

            _tokens.Add(token);
            return Task.FromResult(true);
        }
    }

    public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var active = McpAccessToken.ActiveAt(nowUtc).Compile();
            return Task.FromResult(_tokens.FirstOrDefault(token => token.TokenHash == tokenHash && active(token)));
        }
    }

    public Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var token = _tokens.Single(candidate => candidate.Id == id);
            if (token.LastUsedUtc is null || token.LastUsedUtc < touchedBeforeUtc)
            {
                token.LastUsedUtc = usedUtc;
                LastUsedWrites++;
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<McpAccessToken>> ListAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<McpAccessToken>>([.. _tokens]);
        }
    }

    public Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var token = _tokens.SingleOrDefault(candidate => candidate.Id == id);
            if (token is not null)
            {
                token.RevokedUtc ??= revokedUtc;
            }

            return Task.FromResult(token is not null);
        }
    }
}
