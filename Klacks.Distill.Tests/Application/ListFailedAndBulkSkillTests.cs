// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The list_failed_messages and list_bulk_messages skills ask the read repository for at most the take of the call (twenty without
/// one) and return header data and the failure or pre-check state, flagged as text from outside, with no id of the source.
/// </summary>
[TestFixture]
public class ListFailedAndBulkSkillTests
{
    private IAssistantReadRepository _repository = null!;

    [SetUp]
    public void SetUp() => _repository = Substitute.For<IAssistantReadRepository>();

    [Test]
    public async Task The_failed_list_uses_the_take_of_the_call_and_returns_the_released_fields()
    {
        _repository.ListFailedAsync(7, Arg.Any<CancellationToken>()).Returns([Failed(), Failed()]);

        var result = await new ListFailedMessagesSkill(_repository).ExecuteAsync(Call(("take", 7L)), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeTrue();
        MemberNames(result).ShouldBe(
            [
                "Count", "Total", "Truncated", "Items", "Id", "ReceivedUtc", "Platform", "AccountName", "SenderName", "SenderAddress", "Subject", "FailureReason",
                "Attempts",
            ],
            ignoreOrder: true);
        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
    }

    [Test]
    public async Task The_bulk_list_uses_the_take_of_the_call_and_returns_the_released_fields()
    {
        _repository.ListBulkAsync(AssistantDefaults.MaxListItems, Arg.Any<CancellationToken>()).Returns([Bulk()]);

        var result = await new ListBulkMessagesSkill(_repository).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeTrue();
        MemberNames(result).ShouldBe(
            ["Count", "Total", "Truncated", "Items", "Id", "ReceivedUtc", "Platform", "AccountName", "SenderName", "SenderAddress", "Subject", "PreChecked", "Promoted"],
            ignoreOrder: true);
        MemberNames(result).Intersect(ForbiddenMemberNames).ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_take_both_lists_ask_for_twenty()
    {
        _repository.ListFailedAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _repository.ListBulkAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

        await new ListFailedMessagesSkill(_repository).ExecuteAsync(Call(), CancellationToken.None);
        await new ListBulkMessagesSkill(_repository).ExecuteAsync(Call(), CancellationToken.None);

        await _repository.Received(1).ListFailedAsync(AssistantDefaults.MaxListItems, Arg.Any<CancellationToken>());
        await _repository.Received(1).ListBulkAsync(AssistantDefaults.MaxListItems, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Both_are_read_only_with_one_optional_take()
    {
        var failed = new ListFailedMessagesSkill(_repository);
        var bulk = new ListBulkMessagesSkill(_repository);

        failed.Name.ShouldBe("list_failed_messages");
        bulk.Name.ShouldBe("list_bulk_messages");
        foreach (var skill in new IAssistantSkill[] { failed, bulk })
        {
            skill.IsReadOnly.ShouldBeTrue();
            skill.Parameters.Select(parameter => (parameter.Name, parameter.Required)).ShouldBe([("take", false)]);
        }
    }
}
