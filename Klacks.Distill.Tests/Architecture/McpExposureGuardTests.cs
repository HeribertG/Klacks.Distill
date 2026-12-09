// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every assistant skill states explicitly whether it is visible over MCP. The interface member has no default implementation, so a
/// new skill cannot be written without choosing. A read-only skill is <c>Read</c> or <c>Hidden</c>, an action skill is <c>Propose</c> or
/// <c>Hidden</c>, and today's values are pinned: eleven read skills are <c>Read</c>, <c>list_owner_notifications</c> is <c>Hidden</c> (its counts
/// would include deadlines of notes a tool must not see) and <c>get_channel_setup</c>, <c>open_add_account</c>, <c>open_channel_setup</c> and <c>get_setup_playbook</c> are <c>Hidden</c> (the channel guide and its playbook run are a part of Distill's own pages), the nine action skills are <c>Propose</c>.
/// Proven by a read skill marked <c>Propose</c> and an action skill marked <c>Read</c>.
/// </summary>
[TestFixture]
public class McpExposureGuardTests
{
    private static readonly string[] ReadSkillNames =
    [
        AssistantSkillNames.ListNotes, AssistantSkillNames.CountNotes, AssistantSkillNames.SearchNotes, AssistantSkillNames.GetNote,
        AssistantSkillNames.GetPipelineStatus, AssistantSkillNames.ListAccounts, AssistantSkillNames.ListFailedMessages,
        AssistantSkillNames.ListBulkMessages, AssistantSkillNames.GetTokenBudget, AssistantSkillNames.ExplainDistill,
        AssistantSkillNames.GetAssistantState,
    ];

    private static readonly string[] HiddenSkillNames =
        [AssistantSkillNames.ListOwnerNotifications, AssistantSkillNames.GetChannelSetup, AssistantSkillNames.OpenAddAccount, AssistantSkillNames.GetSetupPlaybook,
         AssistantSkillNames.OpenChannelSetup];

    private static readonly string[] ActionSkillNames =
    [
        AssistantSkillNames.StartFetchNow, AssistantSkillNames.SetNotesDone, AssistantSkillNames.SetNotesKeptOpen,
        AssistantSkillNames.SetDailyTokenLimit, AssistantSkillNames.SetNoteLanguage, AssistantSkillNames.SetSpokenReplies,
        AssistantSkillNames.SetReplyVoice, AssistantSkillNames.SetAutomaticReading, AssistantSkillNames.SetReadingInterval,
    ];

    [Test]
    public void The_interface_member_has_no_default_so_every_skill_must_choose()
    {
        var getter = typeof(IAssistantSkill).GetProperty(nameof(IAssistantSkill.McpExposure))!.GetGetMethod()!;

        getter.IsAbstract.ShouldBeTrue();
    }

    [Test]
    public void Every_skill_type_follows_the_exposure_rule()
    {
        var skills = SkillTypes().Select(Instance).ToList();

        skills.Count.ShouldBe(ReadSkillNames.Length + HiddenSkillNames.Length + ActionSkillNames.Length);
        skills.Select(Violation).OfType<string>().ShouldBeEmpty();
    }

    [Test]
    public void Today_eleven_read_skills_are_read_the_owner_notifications_are_hidden_and_the_nine_action_skills_are_propose()
    {
        var byName = SkillTypes().Select(Instance).ToDictionary(skill => skill.Name, skill => skill.McpExposure);

        ReadSkillNames.Where(name => byName[name] != McpExposure.Read).ShouldBeEmpty();
        HiddenSkillNames.Where(name => byName[name] != McpExposure.Hidden).ShouldBeEmpty();
        ActionSkillNames.Where(name => byName[name] != McpExposure.Propose).ShouldBeEmpty();
    }

    [Test]
    public void A_read_skill_marked_propose_is_refused() =>
        Violation(new ReadSkillThatProposes()).ShouldNotBeNull();

    [Test]
    public void An_action_skill_marked_read_is_refused() =>
        Violation(new ActionSkillThatReads()).ShouldNotBeNull();

    [Test]
    public void A_hidden_skill_of_either_kind_is_accepted()
    {
        Violation(new HiddenReadSkill()).ShouldBeNull();
        Violation(new HiddenActionSkill()).ShouldBeNull();
    }

    private static IEnumerable<Type> SkillTypes() =>
        typeof(IAssistantSkill).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IAssistantSkill).IsAssignableFrom(type));

    private static IAssistantSkill Instance(Type type) => (IAssistantSkill)RuntimeHelpers.GetUninitializedObject(type);

    private static string? Violation(IAssistantSkill skill)
    {
        var isAction = skill is IAssistantActionSkill;
        var allowed = isAction ? McpExposure.Propose : McpExposure.Read;
        return skill.McpExposure is McpExposure.Hidden || skill.McpExposure == allowed
            ? null
            : $"{skill.GetType().Name} is {(isAction ? "an action" : "a read")} skill and must not be {skill.McpExposure}";
    }

    private abstract class SampleSkill : IAssistantSkill
    {
        public string Name => string.Empty;

        public string Description => string.Empty;

        public IReadOnlyList<SkillParameter> Parameters => [];

        public abstract bool IsReadOnly { get; }

        public abstract McpExposure McpExposure { get; }

        public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private abstract class SampleActionSkill : SampleSkill, IAssistantActionSkill
    {
        public override bool IsReadOnly => false;

        public AssistantActionKind ActionKind => AssistantActionKind.NotesDone;
    }

    private sealed class ReadSkillThatProposes : SampleSkill
    {
        public override bool IsReadOnly => true;

        public override McpExposure McpExposure => McpExposure.Propose;
    }

    private sealed class ActionSkillThatReads : SampleActionSkill
    {
        public override McpExposure McpExposure => McpExposure.Read;
    }

    private sealed class HiddenReadSkill : SampleSkill
    {
        public override bool IsReadOnly => true;

        public override McpExposure McpExposure => McpExposure.Hidden;
    }

    private sealed class HiddenActionSkill : SampleActionSkill
    {
        public override McpExposure McpExposure => McpExposure.Hidden;
    }
}
