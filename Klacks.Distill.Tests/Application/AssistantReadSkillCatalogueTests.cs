// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Application.Assistant;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The ten read skills together form a valid catalogue: exactly these names, all read-only, one function each for the model.
/// </summary>
[TestFixture]
public class AssistantReadSkillCatalogueTests
{
    private static readonly string[] Names =
    [
        "list_notes", "count_notes", "search_notes", "get_note", "get_pipeline_status", "list_accounts", "list_failed_messages", "list_bulk_messages",
        "get_token_budget", "explain_distill",
    ];

    [Test]
    public void The_ten_skills_form_a_catalogue_with_exactly_the_planned_names_and_all_read_only()
    {
        var repository = Substitute.For<IAssistantReadRepository>();
        IAssistantSkill[] skills =
        [
            new ListNotesSkill(repository, Substitute.For<IDistillClock>()),
            new CountNotesSkill(repository, Substitute.For<IDistillClock>()),
            new SearchNotesSkill(repository, Substitute.For<IDistillClock>()),
            new GetNoteSkill(repository),
            new GetPipelineStatusSkill(Substitute.For<IRequestHandler<GetPipelineStatusQuery, PipelineStatus>>(), repository),
            new ListAccountsSkill(Substitute.For<IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>>()),
            new ListFailedMessagesSkill(repository),
            new ListBulkMessagesSkill(repository),
            new GetTokenBudgetSkill(Substitute.For<ILlmUsageReader>(), Substitute.For<IDistillSettingsProvider>(), Substitute.For<IDistillClock>()),
            new ExplainDistillSkill(new DistillKnowledgeCatalogue()),
        ];

        var catalogue = new AssistantSkillCatalogue(skills);

        catalogue.Functions.Select(function => function.Name).ShouldBe(Names);
        catalogue.Skills.ShouldAllBe(skill => skill.IsReadOnly);
        catalogue.Functions.ShouldAllBe(function => !string.IsNullOrWhiteSpace(function.Description));
    }
}
