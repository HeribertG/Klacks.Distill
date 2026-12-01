// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The list_notes skill hands its filters to the read repository, refuses a value that does not fit with a code, and returns
/// nothing but the released note fields, flagged as text from outside.
/// </summary>
[TestFixture]
public class ListNotesSkillTests
{
    private static readonly string[] ReleasedMembers =
    [
        "Count", "Items", "Id", "ReceivedUtc", "Platform", "AccountName", "SenderName", "SenderAddress", "Subject", "Topic", "Gist",
        "GistWithheld", "ExpectedAction", "Deadline", "Importance", "Kind", "Reason", "State", "ServiceKey",
    ];

    private IAssistantReadRepository _repository = null!;
    private ListNotesSkill _skill = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IAssistantReadRepository>();
        _skill = new ListNotesSkill(_repository);
    }

    [Test]
    public async Task The_filters_reach_the_repository_with_utc_dates()
    {
        var accountId = Guid.NewGuid();
        AssistantNoteQuery? seen = null;
        _repository.ListNotesAsync(Arg.Do<AssistantNoteQuery>(query => seen = query), Arg.Any<CancellationToken>()).Returns([Note()]);

        var result = await _skill.ExecuteAsync(
            Call(
                ("state", "done"), ("min_importance", 4L), ("kind", "request"), ("account_id", accountId.ToString()), ("has_deadline", true),
                ("received_since", "2026-11-01"), ("received_before", "2026-12-01"), ("sort", "received"), ("take", 5L)),
            CancellationToken.None);

        result.Success.ShouldBeTrue();
        seen.ShouldNotBeNull();
        seen.State.ShouldBe(NoteStateFilter.Done);
        seen.MinImportance.ShouldBe(4);
        seen.Kind.ShouldBe(NoteKind.Request);
        seen.AccountId.ShouldBe(accountId);
        seen.HasDeadline.ShouldBe(true);
        seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        seen.ReceivedSinceUtc!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        seen.ReceivedBeforeUtc!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        seen.Sort.ShouldBe(NoteSort.Received);
        seen.Take.ShouldBe(5);
    }

    [Test]
    public async Task Without_arguments_the_query_is_the_default_one()
    {
        AssistantNoteQuery? seen = null;
        _repository.ListNotesAsync(Arg.Do<AssistantNoteQuery>(query => seen = query), Arg.Any<CancellationToken>()).Returns([]);

        (await _skill.ExecuteAsync(Call(), CancellationToken.None)).Success.ShouldBeTrue();

        seen.ShouldBe(new AssistantNoteQuery());
    }

    [TestCase("account_id", "not-a-guid", AssistantSkillErrors.InvalidId)]
    [TestCase("state", "everything", AssistantSkillErrors.InvalidParameter)]
    [TestCase("kind", "spam", AssistantSkillErrors.InvalidParameter)]
    [TestCase("sort", "random", AssistantSkillErrors.InvalidParameter)]
    [TestCase("has_deadline", "maybe", AssistantSkillErrors.InvalidParameter)]
    public async Task A_value_that_does_not_fit_gives_a_code_and_never_reaches_the_repository(string name, string value, string code)
    {
        var result = await _skill.ExecuteAsync(Call((name, value)), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(code);
        await _repository.DidNotReceiveWithAnyArgs().ListNotesAsync(default!, default);
    }

    [Test]
    public async Task The_result_carries_the_released_fields_only_and_is_flagged_as_external_content()
    {
        _repository.ListNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>()).Returns([Note(), Note()]);

        var result = await _skill.ExecuteAsync(Call(), CancellationToken.None);

        result.ContainsExternalContent.ShouldBeTrue();
        result.IsDistillAuthored.ShouldBeFalse();
        MemberNames(result).ShouldBe(ReleasedMembers, ignoreOrder: true);
        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
    }

    [Test]
    public void It_is_read_only_and_names_its_parameters()
    {
        _skill.IsReadOnly.ShouldBeTrue();
        _skill.Name.ShouldBe("list_notes");
        _skill.Parameters.Select(parameter => parameter.Name).ShouldBe(
            ["state", "min_importance", "kind", "account_id", "has_deadline", "received_since", "received_before", "sort", "take"]);
        _skill.Parameters.ShouldAllBe(parameter => !parameter.Required);
        _skill.Parameters.Single(parameter => parameter.Name == "state").EnumValues.ShouldBe(["open", "stepped_back", "done", "all"]);
        _skill.Parameters.Single(parameter => parameter.Name == "take").Description.ShouldContain(AssistantDefaults.MaxListItems.ToString());
    }
}
