// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reads a setup playbook for the model, in English: without a parameter the playbook the owner is in, with the current step and the
/// last errors; with a key any playbook (the key of the playbook the owner is in reads it like no key). It reads the shipped playbooks and a copy of where the run stands, changes nothing, and its
/// result names no account, no address and no credential. While the Microsoft sign-in is switched off, the steps are the ones the
/// owner sees (the step for that case in place of the one that would show a code). Hidden from MCP: the run is a part of Distill's own
/// pages.
/// </summary>
/// <param name="runs">Reads where the run stands</param>
/// <param name="catalogue">The shipped playbooks</param>
public sealed class GetSetupPlaybookSkill(SetupPlaybookRunReader runs, SetupPlaybookCatalogue catalogue) : IAssistantSkill
{
    private const string Text =
        "Read a setup playbook: what the owner should have ready for a channel or a mail provider, the steps with their reasons, the known stumbles per error, and the facts with source and whether they are verified. Without a parameter it returns the playbook the owner is in right now, the current step and the last errors. It never names an account, an address or a credential.";

    private const string PlaybookText = "The key of a playbook to read. Leave it out to read the playbook the owner is in right now.";

    public string Name => AssistantSkillNames.GetSetupPlaybook;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters =>
        [new(AssistantSkillParameterNames.Playbook, PlaybookText, SkillParameterType.Enum, false, Keys())];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Hidden;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var current = runs.Current();
        if (SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Playbook) is { } key)
        {
            if (catalogue.Find(key) is not { } asked)
            {
                return Task.FromResult(SkillResult.Failure(AssistantSkillErrors.InvalidParameter));
            }

            if (current?.Playbook.Key != asked.Key)
            {
                return Task.FromResult(SkillResult.Ok(Describe(asked, false, null, []), isDistillAuthored: true));
            }
        }

        var result = current is null
            ? new AssistantSetupPlaybookResult(false, null, null, null, [], [], null, [], [], [], Keys())
            : Describe(current.Playbook, true, current.StepId, current.RecentErrors);
        return Task.FromResult(SkillResult.Ok(result, isDistillAuthored: true));
    }

    private List<string> Keys() => [.. catalogue.All.Select(playbook => playbook.Key)];

    private AssistantSetupPlaybookResult Describe(
        SetupPlaybook playbook, bool runActive, string? currentStep, IReadOnlyList<string> lastErrors) =>
        new(
            runActive,
            playbook.Key,
            playbook.Kind.ToString(),
            playbook.Name.En,
            [.. playbook.Prepare.Select(line => line.En)],
            [.. playbook.Steps.Select(step => runs.StepShown(playbook, step))
                .Select(step => new AssistantSetupPlaybookStep(step.Id, step.Title.En, step.Text.En, step.Why.En))],
            currentStep,
            lastErrors,
            [.. playbook.Stumbles.Select(stumble => new AssistantSetupPlaybookStumble(stumble.Error, stumble.Explain.En, stumble.Next.En))],
            [.. playbook.Facts.Select(fact => new AssistantSetupPlaybookFact(fact.Claim, fact.Source, fact.Checked, fact.Verified))],
            Keys());
}
