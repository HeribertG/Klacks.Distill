// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every skill a connected tool can call (<see cref="McpExposure.Read"/>) reads its data from the filtered
/// <see cref="IAssistantReadRepository"/> or from a source listed here for exactly that skill; the clock is no data source. A new
/// constructor dependency of such a skill, or a new skill marked <c>Read</c>, breaks this test until the source is checked against the
/// exclusion rules (notes excluded from AI, notify-only accounts) and listed. A listed skill that is no longer <c>Read</c> must leave the
/// list. Proven by a bad sample.
/// </summary>
[TestFixture]
public class McpReadSkillDataSourceGuardTests
{
    private static readonly Type[] FilteredSources = [typeof(IAssistantReadRepository), typeof(IDistillClock)];

    private static readonly Dictionary<Type, Type[]> AllowlistedSources = new()
    {
        [typeof(GetPipelineStatusSkill)] = [typeof(IRequestHandler<GetPipelineStatusQuery, PipelineStatus>)],
        [typeof(ListAccountsSkill)] = [typeof(IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>)],
        [typeof(ExplainDistillSkill)] = [typeof(DistillKnowledgeCatalogue)],
        [typeof(GetAssistantStateSkill)] = [typeof(IDistillSettingsProvider), typeof(ISpeechSettingsReader)],
        [typeof(GetTokenBudgetSkill)] = [typeof(ILlmUsageReader), typeof(IDistillSettingsProvider)],
    };

    [Test]
    public void Every_read_skill_reads_only_from_the_filtered_repository_or_its_allowlisted_sources()
    {
        var readSkills = ReadSkillTypes().ToList();

        readSkills.Count.ShouldBeGreaterThan(0);
        readSkills.SelectMany(Violations).ShouldBeEmpty();
    }

    [Test]
    public void Every_allowlisted_skill_is_still_a_read_skill()
    {
        var readSkills = ReadSkillTypes().ToHashSet();

        AllowlistedSources.Keys.Where(type => !readSkills.Contains(type)).Select(type => type.Name).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_read_skill_with_an_unlisted_source() =>
        Violations(typeof(ReadSkillWithForeignSource)).ShouldBe([$"{nameof(ReadSkillWithForeignSource)}: {nameof(IMcpCallLogRepository)}"]);

    private static IEnumerable<Type> ReadSkillTypes() =>
        typeof(IAssistantSkill).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(IAssistantSkill).IsAssignableFrom(type))
            .Where(type => ((IAssistantSkill)RuntimeHelpers.GetUninitializedObject(type)).McpExposure == McpExposure.Read);

    private static IEnumerable<string> Violations(Type skill)
    {
        var allowed = FilteredSources.Concat(AllowlistedSources.GetValueOrDefault(skill) ?? []).ToHashSet();
        return skill.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .Where(type => !allowed.Contains(type))
            .Select(type => $"{skill.Name}: {type.Name}")
            .Distinct();
    }

    private sealed class ReadSkillWithForeignSource(IMcpCallLogRepository callLog, IAssistantReadRepository notes) : IAssistantSkill
    {
        public string Name => callLog.ToString() + notes;

        public string Description => string.Empty;

        public IReadOnlyList<SkillParameter> Parameters => [];

        public bool IsReadOnly => true;

        public McpExposure McpExposure => McpExposure.Read;

        public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
