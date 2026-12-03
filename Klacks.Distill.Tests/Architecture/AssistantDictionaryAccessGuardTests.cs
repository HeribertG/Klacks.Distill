// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No skill can reach the masking dictionary: the dictionary reads every reference, also those excluded from AI, so no type that
/// implements <see cref="IAssistantSkill"/> may take <see cref="IAssistantDictionarySource"/>, its implementation or its values in a
/// constructor, field or property. A skill that did would hand names of excluded messages to the model. Proven by a bad sample.
/// </summary>
[TestFixture]
public class AssistantDictionaryAccessGuardTests
{
    private static readonly Type[] ForbiddenTypes =
        [typeof(IAssistantDictionarySource), typeof(AssistantDictionarySource), typeof(AssistantDictionaryValues)];

    [Test]
    public void No_skill_depends_on_the_dictionary_source()
    {
        var skills = SkillTypes().ToList();

        skills.Count.ShouldBeGreaterThan(0);
        skills.Where(DependsOnDictionary).Select(type => type.FullName).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_skill_with_the_source_in_its_constructor()
    {
        DependsOnDictionary(typeof(SkillTakingTheSource)).ShouldBeTrue();
    }

    [Test]
    public void The_guard_detects_a_skill_with_the_source_in_a_field()
    {
        DependsOnDictionary(typeof(SkillHoldingTheValues)).ShouldBeTrue();
    }

    [Test]
    public void The_guard_leaves_a_skill_without_the_dictionary_alone()
    {
        DependsOnDictionary(typeof(SkillWithoutTheSource)).ShouldBeFalse();
    }

    private static IEnumerable<Type> SkillTypes() =>
        typeof(IAssistantSkill).Assembly.GetTypes().Where(type => type.IsClass && typeof(IAssistantSkill).IsAssignableFrom(type));

    private static bool DependsOnDictionary(Type type)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var usedTypes = type.GetConstructors(All).SelectMany(constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType))
            .Concat(type.GetFields(All).Select(field => field.FieldType))
            .Concat(type.GetProperties(All).Select(property => property.PropertyType));
        return usedTypes.Any(IsForbidden);
    }

    private static bool IsForbidden(Type used) =>
        ForbiddenTypes.Any(forbidden => forbidden.IsAssignableFrom(used))
        || (used.IsGenericType && used.GetGenericArguments().Any(IsForbidden));

    private abstract class SkillBase : IAssistantSkill
    {
        public string Name => string.Empty;

        public string Description => string.Empty;

        public IReadOnlyList<Klacks.Distill.Api.Application.Assistant.Skills.SkillParameter> Parameters => [];

        public bool IsReadOnly => true;

        public McpExposure McpExposure => McpExposure.Read;

        public Task<Klacks.Distill.Api.Application.Assistant.Skills.SkillResult> ExecuteAsync(
            IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class SkillTakingTheSource(IAssistantDictionarySource source) : SkillBase
    {
        public bool Has => source is not null;
    }

    private sealed class SkillHoldingTheValues : SkillBase
    {
        public AssistantDictionaryValues? Values;
    }

    private sealed class SkillWithoutTheSource(IAssistantReadRepository repository) : SkillBase
    {
        public bool Has => repository is not null;
    }
}
