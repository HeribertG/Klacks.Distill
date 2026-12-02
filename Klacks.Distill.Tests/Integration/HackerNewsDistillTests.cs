// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.HackerNewsPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Hacker News account in Distill mode over the real pipeline, chat pass and Hacker News reader against the in-memory API: one
/// distilled note per reply, a reply that waits while no model is usable and is then read again by its item id, a reply that is gone,
/// the time limit of the re-read, and a prompt that holds the reply text but no id.
/// </summary>
[TestFixture]
public class HackerNewsDistillTests
{
    private const string Hello = "Nice work, Anna here";

    private HackerNewsPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new HackerNewsPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.Distill);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_distill_account_gets_one_distilled_note_per_reply()
    {
        _rig.AddStory(kids: [ReplyId(1), ReplyId(2)]);
        _rig.AddReply(1, text: "<p>" + Hello + "</p>");
        _rig.AddReply(2);

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(2);
        result.Notified.ShouldBe(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(1), ExternalId(2)]);
        _rig.Distiller.Messages.ShouldAllBe(message =>
            message.Platform == MessagePlatform.HackerNews && message.ChatContext == ChatContext.Reply && message.Context == null);
        _rig.Distiller.Messages[0].BodyText.ShouldBe(Hello);
        var references = await RefsAsync();
        references.ShouldAllBe(reference => !reference.ExcludedFromAi && reference.State == ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(2);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_reply_is_read_again_and_distilled()
    {
        _rig.Llm.Configured = false;
        _rig.AddStory(kids: [ReplyId(1)]);
        _rig.AddReply(1, text: "<p>" + Hello + "</p>");
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        var requestsBefore = ReplyRequests();

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(1);
        ReplyRequests().ShouldBe(requestsBefore + 1);
        _rig.Distiller.Messages.Single().BodyText.ShouldBe(Hello);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Distilled);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_reply_that_is_gone_is_marked_gone()
    {
        _rig.Llm.Configured = false;
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.Server.Handler.RemoveItem(ReplyId(1).ToString());

        var result = await _rig.RunAsync();

        result.Failed.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Failed);
    }

    [Test]
    public async Task A_waiting_reply_that_was_deleted_is_marked_gone()
    {
        _rig.Llm.Configured = false;
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.AddReply(1, deleted: true);

        var result = await _rig.RunAsync();

        result.Failed.ShouldBe(1);
        _rig.Distiller.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task The_time_limit_in_the_re_read_writes_hacker_news_time_limit()
    {
        _rig.Llm.Configured = false;
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        var replyPath = FakeHackerNewsHttpHandler.ItemPath(ReplyId(1).ToString());
        _rig.Server.DuringRequest = request =>
        {
            if (request.Path == replyPath)
            {
                _rig.Time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            }
        };

        await _rig.RunAsync();

        (await ReadAccountAsync()).LastError.ShouldBe(SourceAccountErrors.HackerNewsTimeLimit);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Pending);
    }

    [Test]
    public async Task The_prompt_holds_the_reply_text_as_a_body_field_and_no_ids()
    {
        _rig.AddStory(kids: [ReplyId(1)]);
        _rig.AddReply(1, text: "<p>" + Hello + "</p>");

        await _rig.RunAsync();

        var message = _rig.Distiller.Messages.Single();
        var prompt = ChatDistillerPrompt.UserText(message);
        prompt.ShouldContain(Hello);
        prompt.ShouldContain("Platform: HackerNews");
        prompt.ShouldNotContain(ReplyId(1).ToString());
        prompt.ShouldNotContain(Story.ToString());
        prompt.ShouldNotContain(ExternalId(1));
    }

    private int ReplyRequests() =>
        _rig.Server.Handler.Paths.Count(path => path == FakeHackerNewsHttpHandler.ItemPath(ReplyId(1).ToString()));
}
