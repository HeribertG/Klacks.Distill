// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The tools a token may see and call, taken from the assistant's skill catalogue and filtered by the exposure each skill declares. In
/// this delivery every access mode sees the skills marked <see cref="McpExposure.Read"/> and nothing else: a skill that only proposes an
/// action, or is hidden, is no tool for any token, and an unknown access mode sees none. A name is looked up in the catalogue and
/// answered only when the token may see that skill, so a hidden skill and a name that does not exist cannot be told apart.
/// </summary>
/// <param name="catalogue">The skills of the assistant in the order they are offered</param>
public sealed class McpToolCatalog(AssistantSkillCatalogue catalogue)
{
    public IReadOnlyList<McpToolDescriptor> ToolsFor(McpAccessMode accessMode) =>
        Visible(accessMode)
            .Select(skill => new McpToolDescriptor(
                skill.Name, skill.Description, AssistantSkillSchemaBuilder.InputSchema(skill), skill.IsReadOnly))
            .ToList();

    /// <param name="accessMode">What the calling token may do</param>
    /// <param name="name">The tool name the caller sent</param>
    public IAssistantSkill? Find(McpAccessMode accessMode, string? name) =>
        catalogue.Find(name) is { } skill && Visible(accessMode).Contains(skill) ? skill : null;

    private IEnumerable<IAssistantSkill> Visible(McpAccessMode accessMode) => accessMode switch
    {
        McpAccessMode.Read or McpAccessMode.ReadAndPropose => catalogue.Skills.Where(skill => skill.McpExposure == McpExposure.Read && skill.IsReadOnly),
        _ => [],
    };
}
