// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The pseudonym maps of the masked MCP tokens, one per token id, in memory only and never stored (a restart starts empty). A map lives
/// as long as its token keeps calling: one unused for <see cref="McpDefaults.PseudonymMapLifetimeHours"/> hours is removed on the next
/// access. A new map begins in place of the old one when it holds <see cref="McpDefaults.MaxPseudonymMapTokens"/> tokens, when one kind
/// comes within <see cref="McpDefaults.PseudonymOrdinalHeadroom"/> of the last number, or when the caller rotates it after the numbers
/// ran out during a call; the tokens of the old map are then unknown. Two tokens never share a map. The dictionary of maps is locked;
/// a map itself is not thread-safe and relies on one call per token at a time. The string form prints counts only.
/// </summary>
/// <param name="timeProvider">Current time, for the idle lifetime</param>
public sealed class McpPseudonymMapStore(TimeProvider timeProvider)
{
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromHours(McpDefaults.PseudonymMapLifetimeHours);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (PseudonymMap Map, DateTimeOffset LastUsed)> _maps = [];

    /// <summary>The map of this token for the call about to run; a new one when there was none, it was idle too long or it is full.</summary>
    /// <param name="tokenId">The id of the MCP token</param>
    public PseudonymMap MapFor(Guid tokenId)
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            RemoveIdle(now);
            var map = _maps.TryGetValue(tokenId, out var held) && !IsFull(held.Map) ? held.Map : new PseudonymMap();
            _maps[tokenId] = (map, now);
            return map;
        }
    }

    /// <summary>Begins a new map for this token, after the numbers of the old one ran out during a call.</summary>
    /// <param name="tokenId">The id of the MCP token</param>
    public void Rotate(Guid tokenId)
    {
        lock (_gate)
        {
            _maps[tokenId] = (new PseudonymMap(), timeProvider.GetUtcNow());
        }
    }

    public override string ToString()
    {
        lock (_gate)
        {
            return $"{nameof(McpPseudonymMapStore)} (maps = {_maps.Count}, tokens = {_maps.Values.Sum(held => held.Map.TokenCount)})";
        }
    }

    private static bool IsFull(PseudonymMap map) =>
        map.TokenCount >= McpDefaults.MaxPseudonymMapTokens
        || map.HighestOrdinal >= PseudonymDefaults.MaxOrdinal - McpDefaults.PseudonymOrdinalHeadroom;

    private void RemoveIdle(DateTimeOffset now)
    {
        foreach (var tokenId in _maps.Where(entry => now - entry.Value.LastUsed >= IdleLifetime).Select(entry => entry.Key).ToList())
        {
            _maps.Remove(tokenId);
        }
    }
}
