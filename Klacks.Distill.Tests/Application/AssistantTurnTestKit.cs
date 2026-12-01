// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Small builders the turn tests share: a stored history message, a masking session over some sender names, and a skill double.
/// </summary>
internal static class AssistantTurnTestKit
{
    internal static AssistantMessage Stored(AssistantRole role, string content) =>
        new() { Id = Guid.NewGuid(), Role = role, Content = content, CreatedUtc = DateTime.UtcNow };

    internal static PseudonymSession Session(params string[] names) => new(PseudonymDictionary.Build(names, [], []));

    internal static FakeAssistantSkill Skill(
        string name, Func<IReadOnlyDictionary<string, object?>, SkillResult>? run = null, IReadOnlyList<SkillParameter>? parameters = null) =>
        new(name, run ?? (_ => SkillResult.Ok(new { Count = 0 })), parameters);
}
