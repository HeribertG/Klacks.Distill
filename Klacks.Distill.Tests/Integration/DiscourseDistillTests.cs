// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Integration.DiscoursePipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Discourse account in Distill mode over the real pipeline, chat pass and Discourse reader against the in-memory forum: one
/// distilled note per post, a post that waits while no model is usable and is then read again by its post id, a post that is gone,
/// and the prompt that the real distiller builds from what the reader produced (the text as the body, no forum host, no ids).
/// </summary>
[TestFixture]
public class DiscourseDistillTests
{
    private const string Hello = "Hello Anna";

    private DiscoursePipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new DiscoursePipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.Distill);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_distill_account_gets_one_distilled_note_per_post()
    {
        _rig.Add(1, text: Hello);
        _rig.Add(2, DiscourseNotificationTypes.Replied);
        _rig.Add(3, DiscourseNotificationTypes.PrivateMessage);

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(3);
        result.Notified.ShouldBe(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([PostId(1), PostId(2), PostId(3)]);
        _rig.Distiller.Messages.Select(message => message.ChatContext).ShouldBe([ChatContext.Mention, ChatContext.Reply, ChatContext.DirectMessage]);
        _rig.Distiller.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Discourse);
        _rig.Distiller.Messages[0].BodyText.ShouldBe(Hello);
        var references = await RefsAsync();
        references.Count.ShouldBe(3);
        references.ShouldAllBe(reference => !reference.ExcludedFromAi && reference.State == ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(3);
        (await check.MessageNotes.AsNoTracking().ToListAsync()).ShouldAllBe(note => !note.WithoutAi);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_post_is_read_again_and_distilled()
    {
        _rig.Llm.Configured = false;
        _rig.Add(1, text: Hello);
        var blocked = await _rig.RunAsync();
        blocked.SkippedNoLlm.ShouldBe(1);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Pending);
        _rig.Llm.Configured = true;

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(1);
        _rig.Forum.Handler.RequestsFor(FakeDiscourseForum.PostPath(PostBase + 1)).Count.ShouldBeGreaterThan(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([PostId(1)]);
        _rig.Distiller.Messages.Single().BodyText.ShouldBe(Hello);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_post_that_is_gone_is_marked_gone()
    {
        _rig.Llm.Configured = false;
        _rig.Add(1);
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.Forum.Handler.On(FakeDiscourseForum.PostPath(PostBase + 1), _ => FakeDiscourseForum.Status(HttpStatusCode.NotFound));

        var result = await _rig.RunAsync();

        result.Failed.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Failed);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_prompt_holds_the_text_as_body_and_no_host_or_ids()
    {
        _rig.Add(1, DiscourseNotificationTypes.PrivateMessage, text: Hello);
        await _rig.RunAsync();
        var message = _rig.Distiller.Messages.Single();
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = true, Content = "{}", Usage = new LLMUsage() });
        var llm = new ConfiguredLlm(provider, FakeLlmProviderFactory.ApiModelId);
        var account = new SourceAccount
        {
            Id = AccountId, Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, ProcessingMode = SourceProcessingMode.Distill,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, Platform = MessagePlatform.Discourse, ExcludedFromAi = false,
            ChatContext = ChatContext.DirectMessage,
        };

        await new MessageDistiller().DistillAsync(
            llm, account, reference, message, DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None);

        var request = provider.ReceivedCalls().First().GetArguments().OfType<LLMProviderRequest>().Single();
        request.SystemPrompt.ShouldBe(ChatDistillerPrompt.SystemText(DistillerDefaults.DefaultNoteLanguage));
        request.Message.ShouldBe(ChatDistillerPrompt.UserText(message));
        request.Message.ShouldContain(Hello);
        request.Message.ShouldContain("Where: Direct message");
        request.Message.ShouldContain("Platform: Discourse");
        foreach (var forbidden in new[] { DefaultHost, Id(1), PostId(1), Key, ClientId })
        {
            request.Message.ShouldNotContain(forbidden);
        }
    }
}
