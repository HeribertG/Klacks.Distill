// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The assistant's skill catalogue only reads: every type of the API assembly that implements <see cref="IAssistantSkill"/> declares
/// <c>IsReadOnly = true</c>, and takes nothing but the allowed read-side dependencies in a constructor, field or property: the model
/// facing read repository, the usage reader, the settings provider, the clock, the availability reader of the channel kinds, the knowledge catalogue, the navigation state of the turn (it records one kind to open, never data), the shipped setup playbooks and the reader of the playbook run (embedded files and a copy of in-memory state; the skill gets no access to the store that changes the run) and the handler of a query
/// (a request type of <c>Application.Queries</c>, never of <c>Application.Commands</c>). Each allowed interface has reader-named
/// methods only (List, Search, Find, Count, Get, and the single method ReadAsync of the availability reader), so a write method added later to one of them fails here. The count of skill types
/// is pinned to the nine of delivery 1 plus count_notes and get_assistant_state (delivery 3) and list_owner_notifications (delivery 5) plus get_channel_setup, open_add_account and open_channel_setup (channel guide) plus get_setup_playbook (setup playbooks); another read skill is a conscious change of
/// this test. The action skills (<see cref="IAssistantActionSkill"/>, delivery 3) say honestly that they are not read-only and take
/// nothing but the proposer: never the executor, the mediator, a command handler or a write repository; a read skill may not take the
/// proposer. Proven by bad samples (a skill that
/// declares itself writable, one that takes the usage repository, one that takes the handler of a command). The catalogue itself
/// refuses a writable skill (<c>AssistantSkillCatalogueTests</c>) and the application resolves fifteen read-only skills
/// (<c>AssistantSkillRegistrationTests</c>).
/// </summary>
[TestFixture]
public class AssistantCatalogueReadOnlyGuardTests
{
    private const int ReadSkillCount = 16;
    private const int ActionSkillCount = 9;
    private const BindingFlags AllMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly string[] ReaderPrefixes = ["List", "Search", "Find", "Count", "Get"];

    private static readonly string[] ReaderMethods = [nameof(IChannelAvailabilityReader.ReadAsync)];

    private static readonly Type[] AllowedInterfaces =
        [typeof(IAssistantReadRepository), typeof(ILlmUsageReader), typeof(IDistillSettingsProvider), typeof(IDistillClock), typeof(ISpeechSettingsReader),
         typeof(IChannelAvailabilityReader)];

    private static readonly Type[] AllowedActionInterfaces = [typeof(IAssistantActionProposer)];

    private static readonly Type[] AllowedClasses =
        [typeof(DistillKnowledgeCatalogue), typeof(AssistantNavigationTurnState), typeof(SetupPlaybookRunReader), typeof(SetupPlaybookCatalogue)];

    [Test]
    public void Every_skill_type_declares_itself_read_only()
    {
        var skills = SkillTypes().ToList();

        skills.Count.ShouldBe(ReadSkillCount);
        skills.Where(type => !DeclaresReadOnly(type)).Select(type => type.Name).ShouldBeEmpty();
    }

    [Test]
    public void Every_skill_type_takes_only_allowed_read_dependencies()
    {
        SkillTypes().SelectMany(type => ForbiddenDependencies(type).Select(used => $"{type.Name}: {used}")).ShouldBeEmpty();
    }

    [Test]
    public void Every_action_skill_says_it_is_not_read_only_and_takes_the_proposer_only()
    {
        var skills = ActionSkillTypes().ToList();

        skills.Count.ShouldBe(ActionSkillCount);
        skills.Where(DeclaresReadOnly).Select(type => type.Name).ShouldBeEmpty();
        skills.SelectMany(type => ForbiddenActionDependencies(type).Select(used => $"{type.Name}: {used}")).ShouldBeEmpty();
    }

    [Test]
    public void A_skill_that_injects_a_write_command_handler_is_refused() =>
        ForbiddenActionDependencies(typeof(ActionSkillWithCommandHandler)).Count.ShouldBe(1);

    [Test]
    public void A_skill_that_injects_the_executor_is_refused() =>
        ForbiddenActionDependencies(typeof(ActionSkillWithExecutor)).ShouldBe([nameof(AssistantActionExecutor)]);

    [Test]
    public void A_skill_that_injects_a_write_repository_or_the_mediator_is_refused() =>
        ForbiddenActionDependencies(typeof(ActionSkillWithWriters)).ShouldBe([nameof(IDistillSettingsRepository), nameof(IMediator)], ignoreOrder: true);

    [Test]
    public void Only_action_skills_may_inject_the_proposer()
    {
        ForbiddenDependencies(typeof(ReadSkillWithProposer)).ShouldBe([nameof(IAssistantActionProposer)]);
        ForbiddenActionDependencies(typeof(ActionSkillWithProposer)).ShouldBeEmpty();
    }

    [Test]
    public void The_allowed_interfaces_have_reader_named_methods_only()
    {
        AllowedInterfaces.SelectMany(ReaderViolations).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_skill_that_declares_itself_writable()
    {
        DeclaresReadOnly(typeof(WritableSkill)).ShouldBeFalse();
    }

    [Test]
    public void The_guard_detects_a_skill_that_takes_the_usage_repository()
    {
        ForbiddenDependencies(typeof(SkillWithUsageRepository)).ShouldBe([nameof(ILlmUsageRepository)]);
    }

    [Test]
    public void The_guard_detects_a_skill_that_takes_the_handler_of_a_command()
    {
        ForbiddenDependencies(typeof(SkillWithCommandHandler)).Count.ShouldBe(1);
    }

    [Test]
    public void The_guard_detects_a_skill_that_holds_the_history_repository_in_a_field()
    {
        ForbiddenDependencies(typeof(SkillWithHistoryField)).ShouldBe([nameof(IAssistantHistoryRepository)]);
    }

    [Test]
    public void The_guard_detects_an_interface_with_a_write_method()
    {
        ReaderViolations(typeof(IWritingReader)).ShouldBe(["IWritingReader.DeleteNotesAsync"]);
    }

    [Test]
    public void The_guard_leaves_a_skill_with_read_dependencies_alone()
    {
        DeclaresReadOnly(typeof(ReadingSkill)).ShouldBeTrue();
        ForbiddenDependencies(typeof(ReadingSkill)).ShouldBeEmpty();
    }

    private static IEnumerable<Type> SkillTypes() =>
        typeof(IAssistantSkill).Assembly.GetTypes().Where(type =>
            type.IsClass && !type.IsAbstract && typeof(IAssistantSkill).IsAssignableFrom(type) && !typeof(IAssistantActionSkill).IsAssignableFrom(type));

    private static IEnumerable<Type> ActionSkillTypes() =>
        typeof(IAssistantSkill).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IAssistantActionSkill).IsAssignableFrom(type));

    private static List<string> ForbiddenActionDependencies(Type type) =>
        Dependencies(type).Where(dependency => !AllowedActionInterfaces.Contains(dependency) && !IsValueOrFramework(dependency))
            .Select(dependency => dependency.Name).Distinct().ToList();

    private static IEnumerable<Type> Dependencies(Type type) =>
        type.GetConstructors(AllMembers).SelectMany(constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType))
            .Concat(type.GetFields(AllMembers).Select(field => field.FieldType))
            .Concat(type.GetProperties(AllMembers).Select(property => property.PropertyType));

    private static bool DeclaresReadOnly(Type type) =>
        (bool)typeof(IAssistantSkill).GetProperty(nameof(IAssistantSkill.IsReadOnly))!.GetGetMethod()!.Invoke(RuntimeHelpers.GetUninitializedObject(type), null)!;

    private static List<string> ForbiddenDependencies(Type type) =>
        Dependencies(type).Where(dependency => !IsAllowed(dependency)).Select(dependency => dependency.Name).Distinct().ToList();

    private static bool IsAllowed(Type used)
    {
        if (!used.IsGenericType)
        {
            return AllowedInterfaces.Contains(used) || AllowedClasses.Contains(used) || IsValueOrFramework(used);
        }

        if (used.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
        {
            var request = used.GetGenericArguments()[0];
            return string.Equals(request.Namespace, typeof(ListAssistantHistoryQuery).Namespace, StringComparison.Ordinal)
                && request.Name.EndsWith("Query", StringComparison.Ordinal);
        }

        return used.GetGenericArguments().All(IsAllowed);
    }

    private static bool IsValueOrFramework(Type used) =>
        used.IsPrimitive || used.IsEnum || used == typeof(string) || used.Namespace?.StartsWith("System", StringComparison.Ordinal) == true
        || used.Namespace == typeof(AssistantNoteItem).Namespace || used.Namespace == typeof(SkillParameter).Namespace
        || used.Namespace == typeof(EffectiveDistillSettings).Namespace;

    private static IEnumerable<string> ReaderViolations(Type contract) =>
        contract.GetMethods().Where(method => !method.IsSpecialName && !ReaderMethods.Contains(method.Name)
                && !ReaderPrefixes.Any(prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal)))
            .Select(method => $"{contract.Name}.{method.Name}");

    private interface IWritingReader
    {
        Task<int> ListNotesAsync(CancellationToken cancellationToken);

        Task DeleteNotesAsync(CancellationToken cancellationToken);
    }

    private abstract class SampleSkill : IAssistantSkill
    {
        public string Name => string.Empty;

        public string Description => string.Empty;

        public IReadOnlyList<SkillParameter> Parameters => [];

        public virtual bool IsReadOnly => true;

        public virtual McpExposure McpExposure => McpExposure.Read;

        public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class WritableSkill : SampleSkill
    {
        public override bool IsReadOnly => false;
    }

    private sealed class SkillWithUsageRepository(ILlmUsageRepository usage) : SampleSkill
    {
        public bool Has => usage is not null;
    }

    private sealed class SkillWithCommandHandler(IRequestHandler<ClearAssistantHistoryCommand, Unit> clear) : SampleSkill
    {
        public bool Has => clear is not null;
    }

    private sealed class SkillWithHistoryField : SampleSkill
    {
        public IAssistantHistoryRepository? History;
    }

    private abstract class SampleActionSkill : SampleSkill, IAssistantActionSkill
    {
        public override bool IsReadOnly => false;

        public AssistantActionKind ActionKind => AssistantActionKind.NotesDone;
    }

    private sealed class ActionSkillWithCommandHandler(IRequestHandler<SetNoteLanguageCommand, string> set) : SampleActionSkill
    {
        public bool Has => set is not null;
    }

    private sealed class ActionSkillWithExecutor(AssistantActionExecutor executor) : SampleActionSkill
    {
        public bool Has => executor is not null;
    }

    private sealed class ActionSkillWithWriters(IDistillSettingsRepository settings, IMediator mediator) : SampleActionSkill
    {
        public bool Has => settings is not null && mediator is not null;
    }

    private sealed class ActionSkillWithProposer(IAssistantActionProposer proposer) : SampleActionSkill
    {
        public bool Has => proposer is not null;
    }

    private sealed class ReadSkillWithProposer(IAssistantActionProposer proposer) : SampleSkill
    {
        public bool Has => proposer is not null;
    }

    private sealed class ReadingSkill(
        IAssistantReadRepository repository, IRequestHandler<ListAssistantHistoryQuery, IReadOnlyList<AssistantHistoryItem>> history) : SampleSkill
    {
        public bool Has => repository is not null && history is not null;
    }
}
