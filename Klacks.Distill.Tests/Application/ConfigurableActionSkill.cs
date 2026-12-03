// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// An action skill double (not read-only, declares <see cref="McpExposure.Propose"/>) that answers a fixed success, so a test can show
/// that no token reaches it over MCP.
/// </summary>
/// <param name="name">The skill name</param>
internal sealed class ConfigurableActionSkill(string name) : IAssistantActionSkill
{
    public string Name => name;

    public string Description => "A configurable action skill.";

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => false;

    public McpExposure McpExposure => McpExposure.Propose;

    public AssistantActionKind ActionKind => AssistantActionKind.FetchNow;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken) =>
        Task.FromResult(SkillResult.Ok(new { Done = true }));
}
