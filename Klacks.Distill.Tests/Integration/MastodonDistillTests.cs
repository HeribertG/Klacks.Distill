// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MastodonPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Mastodon account in Distill mode over the real pipeline, chat pass and Mastodon reader against the in-memory instance: one
/// distilled note per mention, a message that waits while no model is usable and is then read again by its notification id, a
/// notification that is gone, a message excluded from AI that gets the template note without a request, the time limit and the
/// refused token of the re-read, the daily token budget, and the exclusion guard in front of the real distiller.
/// </summary>
[TestFixture]
public class MastodonDistillTests
{
    private const string Hello = "Hello Anna";

    private MastodonPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MastodonPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.Distill);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_distill_account_gets_one_distilled_note_per_mention()
    {
        _rig.Server.Add(Note(1, content: "<p>" + Hello + "</p>"), Note(2, replyTo: OwnId), Note(3, visibility: "direct"));

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(3);
        result.Notified.ShouldBe(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(1), ExternalId(2), ExternalId(3)]);
        _rig.Distiller.Messages.Select(message => message.ChatContext).ShouldBe([ChatContext.Mention, ChatContext.Reply, ChatContext.DirectMessage]);
        _rig.Distiller.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Mastodon && message.Context == null);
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
    public async Task A_blocked_llm_leaves_the_message_waiting_and_the_cursor_still_moves()
    {
        _rig.Llm.Configured = false;
        _rig.AddMentions(1, 2);

        var result = await _rig.RunAsync();

        result.SkippedNoLlm.ShouldBe(2);
        result.Distilled.ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        var references = await RefsAsync();
        references.ShouldAllBe(reference => reference.State == ProcessingState.Pending && reference.Attempts == 0);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(2));
        _rig.Server.Handler.Requests.ShouldNotContain(request => request.Path.StartsWith(FakeMastodonServer.OnePathPrefix, StringComparison.Ordinal));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_message_is_read_again_by_its_notification_id_and_distilled()
    {
        _rig.Llm.Configured = false;
        _rig.Server.Add(Note(1, content: "<p>" + Hello + "</p>"));
        await _rig.RunAsync();
        _rig.Llm.Configured = true;

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(1);
        _rig.Server.Handler.RequestsFor(FakeMastodonServer.OnePathPrefix + Id(1)).Count.ShouldBe(1);
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(1)]);
        _rig.Distiller.Messages.Single().BodyText.ShouldBe(Hello);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_message_whose_notification_is_gone_is_marked_gone()
    {
        _rig.Llm.Configured = false;
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.Server.Handler.On(FakeMastodonServer.OnePathPrefix + Id(1), _ => FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound));

        var result = await _rig.RunAsync();

        result.Failed.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Failed);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_waiting_message_that_was_excluded_gets_the_template_note_without_a_request()
    {
        await AddPendingReferenceAsync(1, excludedFromAi: true);

        var result = await _rig.RunAsync();

        result.Notified.ShouldBe(1);
        result.Distilled.ShouldBe(0);
        _rig.Server.Handler.Requests.ShouldNotContain(request => request.Path.StartsWith(FakeMastodonServer.OnePathPrefix, StringComparison.Ordinal));
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.WithoutAi.ShouldBeTrue();
        note.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [Test]
    public async Task The_time_limit_in_the_re_read_writes_mastodon_time_limit()
    {
        _rig.Llm.Configured = false;
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.Server.Handler.On(
            FakeMastodonServer.OnePathPrefix + Id(1),
            _ =>
            {
                _rig.Time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
                return FakeHttpAnswer.Json(Note(1).ToJsonString());
            });

        await _rig.RunAsync();

        (await ReadAccountAsync()).LastError.ShouldBe(SourceAccountErrors.MastodonTimeLimit);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Pending);
    }

    [Test]
    public async Task A_401_in_the_re_read_marks_needs_sign_in()
    {
        _rig.Llm.Configured = false;
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.Llm.Configured = true;
        _rig.Server.Handler.Enqueue(FakeMastodonServer.OnePathPrefix + Id(1), FakeHttpAnswer.WithStatus(HttpStatusCode.Unauthorized));

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        _rig.Distiller.Messages.ShouldBeEmpty();
        var reference = (await RefsAsync()).Single();
        reference.State.ShouldBe(ProcessingState.Pending);
        reference.Attempts.ShouldBe(0);
    }

    [Test]
    public async Task AiExclusionGuard_refuses_an_excluded_reference_before_any_provider_call()
    {
        var provider = Substitute.For<ILLMProvider>();
        var llm = new ConfiguredLlm(provider, FakeLlmProviderFactory.ApiModelId);
        var distillAccount = MastodonAccount(SourceProcessingMode.Distill);
        var notifyAccount = MastodonAccount(SourceProcessingMode.NotifyOnly);

        foreach (var (account, reference) in new[]
                 {
                     (distillAccount, MastodonReference(distillAccount, excludedFromAi: true)),
                     (notifyAccount, MastodonReference(notifyAccount, excludedFromAi: false)),
                 })
        {
            AiExclusionGuard.IsAllowed(account, reference).ShouldBeFalse();
            await Should.ThrowAsync<AiExcludedMessageException>(() => new MessageDistiller().DistillAsync(
                llm, account, reference, DirectMessage(), DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None));
        }

        provider.ReceivedCalls().ShouldBeEmpty();
        AiExclusionGuard.IsAllowed(distillAccount, MastodonReference(distillAccount, excludedFromAi: false)).ShouldBeTrue();
    }

    [Test]
    public async Task The_daily_token_budget_applies_like_for_slack()
    {
        _rig.TokenBudget = FakeDistiller.TokensPerCall;
        _rig.AddMentions(1, 3);

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(1);
        result.SkippedForBudget.ShouldBeGreaterThan(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([ExternalId(1)]);
        var references = await RefsAsync();
        references.Single(reference => reference.ExternalId == ExternalId(1)).State.ShouldBe(ProcessingState.Distilled);
        references.Where(reference => reference.ExternalId != ExternalId(1)).ShouldAllBe(reference => reference.State == ProcessingState.Pending);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(3));
    }

    [Test]
    public async Task A_direct_message_in_distill_mode_reaches_the_distiller_only_through_the_guard()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = true, Content = "{}", Usage = new LLMUsage() });
        var llm = new ConfiguredLlm(provider, FakeLlmProviderFactory.ApiModelId);
        var account = MastodonAccount(SourceProcessingMode.Distill);
        var excluded = MastodonReference(account, excludedFromAi: true);
        var allowed = MastodonReference(account, excludedFromAi: false);

        await Should.ThrowAsync<AiExcludedMessageException>(() => new MessageDistiller().DistillAsync(
            llm, account, excluded, DirectMessage(), DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None));
        provider.ReceivedCalls().ShouldBeEmpty();

        await new MessageDistiller().DistillAsync(
            llm, account, allowed, DirectMessage(), DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None);

        var request = provider.ReceivedCalls().First().GetArguments().OfType<LLMProviderRequest>().Single();
        request.SystemPrompt.ShouldBe(ChatDistillerPrompt.SystemText(DistillerDefaults.DefaultNoteLanguage));
        request.Message.ShouldBe(ChatDistillerPrompt.UserText(DirectMessage()));
        request.Message.ShouldContain("Where: Direct message");
        request.Message.ShouldContain("Platform: Mastodon");
        request.Message.ShouldContain(Hello);
    }

    private static SourceAccount MastodonAccount(SourceProcessingMode mode) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, ProcessingMode = mode,
    };

    private static MessageRef MastodonReference(SourceAccount account, bool excludedFromAi) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = account.Id, Platform = MessagePlatform.Mastodon, ExcludedFromAi = excludedFromAi,
        ChatContext = ChatContext.DirectMessage,
    };

    private static SourceMessage DirectMessage() => new(
        0, ExternalId(1), "Bob", "bob@remote.example", string.Empty, Start.AddHours(-1), Hello, false, MessagePlatform.Mastodon,
        ChatContext.DirectMessage);

    private static async Task AddPendingReferenceAsync(int number, bool excludedFromAi)
    {
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, ExternalId = ExternalId(number), Platform = MessagePlatform.Mastodon,
            SenderName = "Bob", SenderAddress = "bob@remote.example", Subject = DefaultHost, ReceivedUtc = Start.AddHours(-2),
            State = ProcessingState.Pending, CreatedUtc = Start.AddHours(-2), ChatContext = ChatContext.Mention, ExcludedFromAi = excludedFromAi,
        });
        await context.SaveChangesAsync();
    }
}
