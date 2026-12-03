// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A read-only skill double: it records the arguments of every call and answers what the test gave it.
/// </summary>
/// <param name="name">The skill name</param>
/// <param name="run">Builds the result from the arguments of a call</param>
/// <param name="parameters">The declared parameters; none when omitted</param>
internal sealed class FakeAssistantSkill(
    string name,
    Func<IReadOnlyDictionary<string, object?>, SkillResult> run,
    IReadOnlyList<SkillParameter>? parameters = null) : IAssistantSkill
{
    internal List<IReadOnlyDictionary<string, object?>> Calls { get; } = [];

    public string Name => name;

    public string Description => "A fake skill.";

    public IReadOnlyList<SkillParameter> Parameters => parameters ?? [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        Calls.Add(arguments);
        return Task.FromResult(run(arguments));
    }
}
