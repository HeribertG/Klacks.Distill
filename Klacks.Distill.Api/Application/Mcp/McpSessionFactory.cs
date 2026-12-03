// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Makes the masking session of one MCP call from the token's own setting alone. Only a token created as
/// <see cref="McpMasking.Unmasked"/> gets the pass-through session; every other value masks, with a dictionary built fresh for the call
/// and the token's map from <see cref="McpPseudonymMapStore"/>. Which model the owner's own assistant uses plays no part: the result
/// always goes to a foreign tool, so a local default model does not switch the masking off here.
/// </summary>
/// <param name="dictionarySource">Builds the masking dictionary from the stored senders and accounts</param>
/// <param name="maps">The per-token pseudonym maps</param>
public sealed class McpSessionFactory(IPseudonymDictionarySource dictionarySource, McpPseudonymMapStore maps)
{
    /// <param name="tokenId">The id of the calling token</param>
    /// <param name="masking">The masking the token was created with</param>
    public async Task<IPseudonymSession> CreateAsync(Guid tokenId, McpMasking masking, CancellationToken cancellationToken)
    {
        if (masking == McpMasking.Unmasked)
        {
            return new PassThroughPseudonymSession();
        }

        var dictionary = await dictionarySource.BuildAsync(cancellationToken);
        return new PseudonymSession(dictionary, maps.MapFor(tokenId));
    }
}
