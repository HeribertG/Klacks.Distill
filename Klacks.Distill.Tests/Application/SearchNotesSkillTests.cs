// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The search_notes skill needs words, hands them and the shared filters to the read repository, and returns the same released
/// fields as the list.
/// </summary>
[TestFixture]
public class SearchNotesSkillTests
{
    private IAssistantReadRepository _repository = null!;
    private SearchNotesSkill _skill = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IAssistantReadRepository>();
        _skill = new SearchNotesSkill(_repository, new FixedClock(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public async Task The_words_and_the_filters_reach_the_repository()
    {
        string? seenWords = null;
        AssistantNoteQuery? seenQuery = null;
        _repository.SearchNotesAsync(
                Arg.Do<string>(words => seenWords = words), Arg.Do<AssistantNoteQuery>(query => seenQuery = query), Arg.Any<CancellationToken>())
            .Returns([Note()]);

        var result = await _skill.ExecuteAsync(Call(("words", "invoice march"), ("state", "all"), ("take", 3L)), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeTrue();
        seenWords.ShouldBe("invoice march");
        seenQuery.ShouldBe(new AssistantNoteQuery { State = NoteStateFilter.All, Take = 3 });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task Without_words_the_skill_answers_with_a_code(string? words)
    {
        var result = await _skill.ExecuteAsync(Call(("words", words)), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        await _repository.DidNotReceiveWithAnyArgs().SearchNotesAsync(default!, default!, default);
    }

    [Test]
    public async Task A_filter_value_that_does_not_fit_gives_a_code()
    {
        var result = await _skill.ExecuteAsync(Call(("words", "invoice"), ("account_id", "x")), CancellationToken.None);

        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidId);
    }

    [Test]
    public async Task The_result_carries_no_member_that_is_not_released()
    {
        _repository.SearchNotesAsync(Arg.Any<string>(), Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>()).Returns([Note()]);

        var result = await _skill.ExecuteAsync(Call(("words", "invoice")), CancellationToken.None);

        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
        MemberNames(result).ShouldContain("Topic");
    }

    [Test]
    public void It_is_read_only_and_requires_the_words()
    {
        _skill.IsReadOnly.ShouldBeTrue();
        _skill.Name.ShouldBe("search_notes");
        _skill.Parameters.Single(parameter => parameter.Required).Name.ShouldBe("words");
        _skill.Parameters.Select(parameter => parameter.Name).ShouldContain("take");
    }
}
