// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The get_note skill looks up one note by its id: an id that is no id or no eligible note is a code for the model, never an
/// exception, and the repository is not asked about an id that is none.
/// </summary>
[TestFixture]
public class GetNoteSkillTests
{
    private IAssistantReadRepository _repository = null!;
    private GetNoteSkill _skill = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IAssistantReadRepository>();
        _skill = new GetNoteSkill(_repository);
    }

    [Test]
    public async Task A_found_note_is_returned_as_one_flagged_item()
    {
        var id = Guid.NewGuid();
        _repository.FindNoteAsync(id, Arg.Any<CancellationToken>()).Returns(Note(id));

        var result = await _skill.ExecuteAsync(Call(("id", id.ToString())), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeTrue();
        result.Data.ShouldBeOfType<AssistantNoteItem>().Id.ShouldBe(id);
        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
    }

    [Test]
    public async Task An_unknown_or_not_eligible_note_is_a_not_found_code()
    {
        var id = Guid.NewGuid();
        _repository.FindNoteAsync(id, Arg.Any<CancellationToken>()).Returns((AssistantNoteItem?)null);

        var result = await _skill.ExecuteAsync(Call(("id", id.ToString())), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.NotFound);
    }

    [TestCase("not-a-guid")]
    [TestCase("")]
    [TestCase(null)]
    public async Task An_id_that_is_none_is_a_code_and_the_repository_is_not_asked(string? id)
    {
        var result = await _skill.ExecuteAsync(Call(("id", id)), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidId);
        await _repository.DidNotReceiveWithAnyArgs().FindNoteAsync(default, default);
    }

    [Test]
    public void It_is_read_only_and_requires_the_id()
    {
        _skill.IsReadOnly.ShouldBeTrue();
        _skill.Name.ShouldBe("get_note");
        _skill.Parameters.Single().Required.ShouldBeTrue();
    }
}
