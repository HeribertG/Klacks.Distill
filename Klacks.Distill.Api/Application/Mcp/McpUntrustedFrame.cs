// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The fixed frame around a tool result whose skill reports text written outside Distill (note texts, senders, subjects, account
/// names): <c>{"untrustedExternalContent": true, "notice": ..., "data": ...}</c>, in that order, so a cut at the length limit can only
/// shorten the data. The notice is the chat's own sentence (<see cref="ToolResultMarkers.UntrustedContentNotice"/>). The frame is put
/// around the data after the masking and after <see cref="McpOutputNet"/>, so its fixed words are neither masked nor checked by the net.
/// </summary>
public static class McpUntrustedFrame
{
    public const string FlagKey = "untrustedExternalContent";
    public const string NoticeKey = "notice";
    public const string DataKey = "data";

    /// <param name="data">The masked result that passed the output net</param>
    public static JsonObject Wrap(JsonNode? data) => new()
    {
        [FlagKey] = true,
        [NoticeKey] = ToolResultMarkers.UntrustedContentNotice,
        [DataKey] = data,
    };
}
