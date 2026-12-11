// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Explains Distill itself: returns the knowledge nugget of one topic from a fixed list. The topic is an enum, never free text, and
/// the nugget is Distill's own text, so it does not pass the masking dictionary. Read-only.
/// </summary>
/// <param name="knowledge">The embedded knowledge nuggets</param>
public sealed class ExplainDistillSkill(DistillKnowledgeCatalogue knowledge) : IAssistantSkill
{
    private const string Text =
        "Explain Distill itself (what the assistant can do, what goes to the model, pseudonymisation, history, notes and their states, the keyboard on the notes page, retention, AI exclusion, token budget, sources, Microsoft mailboxes and their built-in sign-in, the channel setup guide, the setup playbooks and what happens when a setup step fails (the safety net), automatic reading and its interval, passes, the first read of a new account and the stored and given-up messages, own application ids and access keys (Microsoft \"Erweitert\", Telegram api_id and api_hash, the own Slack or Mastodon app), the explain icon, the notifications to the owner, external AI tools that connect to Distill). Use it for every question about how Distill works.";

    private const string TopicText = "The topic to explain.";

    public string Name => AssistantSkillNames.ExplainDistill;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters { get; } =
    [
        new(
            AssistantSkillParameterNames.Topic, TopicText, SkillParameterType.Enum, true,
            Enum.GetValues<DistillKnowledgeTopic>().Select(knowledge.NameOf).ToList()),
    ];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var name = SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Topic)?.Trim().ToLowerInvariant();
        return Task.FromResult(
            knowledge.TryParse(name, out var topic)
                ? SkillResult.Ok(new AssistantKnowledgeResult(name!, knowledge.Read(topic)), isDistillAuthored: true)
                : SkillResult.Failure(AssistantSkillErrors.InvalidParameter));
    }
}
