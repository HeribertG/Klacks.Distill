// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The resources of the MCP server: one per knowledge topic of the assistant, addressed as <c>distill://knowledge/&lt;topic&gt;</c> with the
/// topic in lower snake case. The texts are Distill's own and are not masked; a new topic appears here without a change. Only an
/// address of exactly that form and a listed topic is read; nothing else reaches a lookup.
/// </summary>
/// <param name="knowledge">The embedded knowledge texts</param>
public sealed class McpKnowledgeResources(DistillKnowledgeCatalogue knowledge)
{
    public IReadOnlyList<McpResourceDescriptor> List() =>
        Enum.GetValues<DistillKnowledgeTopic>()
            .Select(topic =>
            {
                var name = knowledge.NameOf(topic);
                return new McpResourceDescriptor(
                    McpDefaults.KnowledgeUriPrefix + name,
                    name,
                    string.Format(CultureInfo.InvariantCulture, McpServerTexts.KnowledgeDescriptionFormat, name),
                    McpDefaults.KnowledgeMimeType);
            })
            .ToList();

    /// <param name="uri">The address the caller asked for</param>
    /// <param name="text">The knowledge text when the address is a listed topic</param>
    public bool TryRead(string? uri, out string text)
    {
        text = string.Empty;
        if (uri is null || !uri.StartsWith(McpDefaults.KnowledgeUriPrefix, StringComparison.Ordinal)
            || !knowledge.TryParse(uri[McpDefaults.KnowledgeUriPrefix.Length..], out var topic))
        {
            return false;
        }

        text = knowledge.Read(topic);
        return true;
    }
}
