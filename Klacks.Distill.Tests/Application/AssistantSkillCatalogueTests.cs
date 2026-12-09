// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class AssistantSkillCatalogueTests
{
    private const int ActionSkillCount = 9;
    private const int ReadAndNavigationSkillCount = 16;

    private static FakeSkill Skill(string name, bool readOnly = true, params SkillParameter[] parameters) =>
        new(name, readOnly, parameters);

    [Test]
    public void The_functions_follow_the_skills_in_order_with_their_parameter_schema()
    {
        var catalogue = new AssistantSkillCatalogue(
        [
            Skill(
                "list_notes",
                true,
                new SkillParameter("take", "How many", SkillParameterType.Integer, false),
                new SkillParameter("state", "Note state", SkillParameterType.Enum, true, EnumValues: ["open", "done"])),
            Skill("get_token_budget"),
        ]);

        catalogue.Functions.Select(function => function.Name).ShouldBe(["list_notes", "get_token_budget"]);
        var listNotes = catalogue.Functions[0];
        listNotes.Description.ShouldBe("Description of list_notes");
        listNotes.RequiredParameters.ShouldBe(["state"]);
        listNotes.Parameters.Keys.ShouldBe(["take", "state"]);
        var state = listNotes.Parameters["state"].ShouldBeOfType<Dictionary<string, object>>();
        state["type"].ShouldBe("string");
        state["enum"].ShouldBeAssignableTo<IEnumerable<string>>().ShouldBe(["open", "done"]);
        ((Dictionary<string, object>)listNotes.Parameters["take"])["type"].ShouldBe("integer");
    }

    [Test]
    public void A_skill_is_found_by_its_name_without_regard_to_case()
    {
        var catalogue = new AssistantSkillCatalogue([Skill("list_notes")]);

        catalogue.Find("LIST_NOTES").ShouldNotBeNull().Name.ShouldBe("list_notes");
        catalogue.Find("delete_everything").ShouldBeNull();
        catalogue.Find(null).ShouldBeNull();
    }

    [Test]
    public void Two_skills_with_the_same_name_are_refused()
    {
        Should.Throw<InvalidOperationException>(() => new AssistantSkillCatalogue([Skill("list_notes"), Skill("list_notes")]));
    }

    [TestCase("ListNotes")]
    [TestCase("ab")]
    [TestCase("1notes")]
    [TestCase("list-notes")]
    [TestCase("list notes")]
    [TestCase("list_notes_with_a_name_that_is_far_too_long_to_be_accepted")]
    public void A_name_that_is_not_snake_case_is_refused(string name)
    {
        Should.Throw<InvalidOperationException>(() => new AssistantSkillCatalogue([Skill(name)]));
    }

    [Test]
    public void A_skill_that_is_not_read_only_is_refused()
    {
        Should.Throw<InvalidOperationException>(() => new AssistantSkillCatalogue([Skill("mark_note_done", readOnly: false)]));
    }

    [Test]
    public void The_refusal_names_the_skill_but_nothing_else()
    {
        var error = Should.Throw<InvalidOperationException>(() => new AssistantSkillCatalogue([Skill("mark_note_done", readOnly: false)]));

        error.Message.ShouldContain("mark_note_done");
    }

    [Test]
    public void The_restricted_catalogue_offers_and_finds_only_read_and_navigation_skills()
    {
        var catalogue = new AssistantSkillCatalogue([new FakeSkill("read_one", true, []), new ConfigurableActionSkill("do_one")]);

        catalogue.RestrictToReadAndNavigation();

        catalogue.Skills.Select(skill => skill.Name).ShouldBe(["read_one"]);
        catalogue.Functions.Select(function => function.Name).ShouldBe(["read_one"]);
        catalogue.Find("do_one").ShouldBeNull();
        catalogue.Find("read_one").ShouldNotBeNull();
    }

    [Test]
    public void Without_the_restriction_nothing_changes()
    {
        var catalogue = new AssistantSkillCatalogue([new FakeSkill("read_one", true, []), new ConfigurableActionSkill("do_one")]);

        catalogue.Skills.Count.ShouldBe(2);
        catalogue.Find("do_one").ShouldNotBeNull();
    }

    [Test]
    public void Every_action_skill_of_distill_is_an_action_skill_by_its_type()
    {
        var skills = typeof(AssistantSkillCatalogue).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IAssistantSkill).IsAssignableFrom(type))
            .ToList();

        skills.Count(type => typeof(IAssistantActionSkill).IsAssignableFrom(type)).ShouldBe(ActionSkillCount);
        skills.Count(type => !typeof(IAssistantActionSkill).IsAssignableFrom(type)).ShouldBe(ReadAndNavigationSkillCount);
    }

    private sealed class FakeSkill(string name, bool isReadOnly, IReadOnlyList<SkillParameter> parameters) : IAssistantSkill
    {
        public string Name => name;

        public string Description => $"Description of {name}";

        public IReadOnlyList<SkillParameter> Parameters => parameters;

        public bool IsReadOnly => isReadOnly;

        public McpExposure McpExposure => isReadOnly ? McpExposure.Read : McpExposure.Propose;

        public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
            Task.FromResult(SkillResult.Ok(null));
    }
}
