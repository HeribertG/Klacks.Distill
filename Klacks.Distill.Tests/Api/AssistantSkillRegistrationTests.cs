// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The assistant's skills and its catalogue are registered in the real application: a scope resolves the catalogue with the fifteen
/// read-only skills and the nine action skills (which say they are not read-only), the proposer, the one store of the open proposal and one navigation state per scope, which the navigation skill writes and the turn reads, and the read side of the usage is the same repository the pipeline writes through.
/// </summary>
[TestFixture]
public class AssistantSkillRegistrationTests
{
    private const int ReadSkillCount = 16;
    private const int ActionSkillCount = 9;

    private DistillApiFactory _factory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [Test]
    public async Task A_scope_resolves_the_catalogue_with_the_read_and_the_action_skills()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var catalogue = scope.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>();

        catalogue.Skills.Count(skill => skill.IsReadOnly && skill is not IAssistantActionSkill).ShouldBe(ReadSkillCount);
        catalogue.Skills.Count(skill => !skill.IsReadOnly && skill is IAssistantActionSkill).ShouldBe(ActionSkillCount);
        catalogue.Functions.Count.ShouldBe(ReadSkillCount + ActionSkillCount);
        scope.ServiceProvider.GetRequiredService<IAssistantActionProposer>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<AssistantNavigationTurnState>()
            .ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<AssistantNavigationTurnState>());
        await using var other = _factory.Services.CreateAsyncScope();
        other.ServiceProvider.GetRequiredService<IPendingAssistantActionStore>()
            .ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<IPendingAssistantActionStore>());
    }

    [Test]
    public async Task The_restriction_of_a_setup_help_turn_stays_in_its_scope()
    {
        await using var restricted = _factory.Services.CreateAsyncScope();
        await using var other = _factory.Services.CreateAsyncScope();

        restricted.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>().RestrictToReadAndNavigation();

        restricted.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>().Functions.Count.ShouldBe(ReadSkillCount);
        other.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>().Functions.Count.ShouldBe(ReadSkillCount + ActionSkillCount);
    }

    [Test]
    public async Task The_navigation_skill_and_the_turn_share_the_navigation_state_of_the_scope()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var overview = await scope.ServiceProvider.GetRequiredService<IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview>>()
            .Handle(new GetChannelSetupQuery(), CancellationToken.None);
        overview.Channels.Single(channel => channel.Kind == SourceKind.Telegram).Available.ShouldBeTrue();
        var skill = scope.ServiceProvider.GetRequiredService<AssistantSkillCatalogue>().Find(AssistantSkillNames.OpenAddAccount);

        var result = await skill.ShouldNotBeNull().ExecuteAsync(
            new Dictionary<string, object?> { [AssistantSkillParameterNames.Kind] = nameof(SourceKind.Telegram) }, CancellationToken.None);

        result.Success.ShouldBeTrue();
        scope.ServiceProvider.GetRequiredService<AssistantNavigationTurnState>().TakePending().ShouldBe(AssistantNavigationRequest.AddAccount(SourceKind.Telegram));
    }

    [Test]
    public async Task The_resolver_and_the_dictionary_sources_are_registered()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IAssistantLlmResolver>().ShouldBeOfType<AssistantLlmResolver>();
        scope.ServiceProvider.GetRequiredService<IPseudonymDictionarySource>().ShouldBeOfType<PseudonymDictionarySource>();
        scope.ServiceProvider.GetRequiredService<IAssistantDictionarySource>().ShouldBeOfType<AssistantDictionarySource>();
    }

    [Test]
    public async Task The_turn_service_is_registered_with_one_gate_for_the_whole_process()
    {
        await using var first = _factory.Services.CreateAsyncScope();
        await using var second = _factory.Services.CreateAsyncScope();

        first.ServiceProvider.GetRequiredService<IAssistantTurnService>().ShouldBeOfType<AssistantTurnService>();
        first.ServiceProvider.GetRequiredService<AssistantTurnGate>().ShouldBeSameAs(second.ServiceProvider.GetRequiredService<AssistantTurnGate>());
    }

    [Test]
    public async Task The_usage_reader_and_the_usage_repository_are_the_same_scoped_object()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ILlmUsageReader>()
            .ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<ILlmUsageRepository>());
    }
}
