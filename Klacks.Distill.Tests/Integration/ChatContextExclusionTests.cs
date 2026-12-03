// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A message flagged "excluded from AI" (captured while the account was notify-only) sits in a thread; after the switch back to
/// Distill a newer reply is distilled through the real reader, the real distiller and a recording provider. Neither the flagged
/// message's text nor its sender's name may appear in any request the provider sees: new replies in a followed thread, a mention in
/// the thread, and the re-read of a waiting reply.
/// </summary>
[TestFixture]
public class ChatContextExclusionTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string TextMarker = "flagged-text-marker-4c2e";
    private const string NameMarker = "flaggedname7d1b";
    private const string ReplyText = "Kannst du das bitte heute noch pruefen?";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string Channel = "C0CHAN01";
    private const string ValidJson =
        """{"topic":"Check","gist":"Anna asks for a check.","expectedAction":"Check","deadline":null,"importance":3,"reason":"Request","language":"en","kind":"Request"}""";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;
    private FakeSlackHttpHandler _slack = null!;
    private List<LLMProviderRequest> _requests = null!;
    private DataProtectionSecretProtector _protector = null!;

    private static string ParentTs => Ts(30);

    private static string ReplyTs => Ts(5);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _requests = [];
        _context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = Self, ProcessingMode = SourceProcessingMode.Distill,
        });
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ChatMessageId.Build(Channel, ParentTs),
            Platform = MessagePlatform.Slack, SenderName = string.Empty, SenderAddress = Bob, Subject = "#general",
            ReceivedUtc = Now.AddMinutes(-30), State = ProcessingState.Distilled, CreatedUtc = Now, ChatContext = ChatContext.Mention,
            ExcludedFromAi = true,
        });
        await _context.SaveChangesAsync();

        _slack = new FakeSlackHttpHandler();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(
            request.Form["user"] == Bob ? SlackJson.User("Bob " + NameMarker, "Bob " + NameMarker, "bob") : SlackJson.User("Anna", "Anna", "anna")));
        _slack.OnJson(
            SlackApiMethods.ConversationsReplies,
            SlackJson.Replies(
                SlackJson.Message(ParentTs, Bob, "<@U0SELF01> " + TextMarker, threadTs: ParentTs, replyCount: 1),
                SlackJson.Message(ReplyTs, Anna, ReplyText, threadTs: ParentTs)));
    }

    [TearDown]
    public async Task TearDown()
    {
        _slack.Dispose();
        await _context.DisposeAsync();
    }

    [Test]
    public async Task A_new_reply_in_a_followed_thread_is_distilled_without_the_flagged_parent()
    {
        await SeedCursorsAsync(
            new ChatCursor
            {
                Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Thread, ConversationId = Channel,
                ThreadTs = ParentTs, ConversationLabel = "#general", LastTs = ParentTs, FollowUntilUtc = Now.AddDays(1),
            });

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        ShouldNotLeakTheFlaggedMessage();
    }

    [Test]
    public async Task A_mention_in_a_thread_is_distilled_without_the_flagged_parent()
    {
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1, SlackJson.Match(Channel, "general", ReplyTs, Anna, ReplyText)));
        await SeedCursorsAsync();

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        ShouldNotLeakTheFlaggedMessage();
    }

    [Test]
    public async Task A_waiting_reply_read_again_is_distilled_without_the_flagged_parent()
    {
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ChatMessageId.Build(Channel, ReplyTs),
            Platform = MessagePlatform.Slack, SenderName = "Anna", SenderAddress = Anna, Subject = "#general (Thread)",
            ReceivedUtc = Now.AddMinutes(-5), State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.ThreadReply,
            ChatThreadTs = ParentTs,
        });
        await _context.SaveChangesAsync();
        await SeedCursorsAsync();

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        ShouldNotLeakTheFlaggedMessage();
    }

    private void ShouldNotLeakTheFlaggedMessage()
    {
        _requests.ShouldNotBeEmpty();
        _requests.ShouldContain(request => request.Message.Contains(ReplyText));
        foreach (var request in _requests)
        {
            var sent = request.SystemPrompt + request.Message;
            sent.ShouldNotContain(TextMarker);
            sent.ShouldNotContain(NameMarker);
            sent.ShouldNotContain(Anna);
            sent.ShouldNotContain(Bob);
            sent.ShouldNotContain(Self);
            sent.ShouldNotContain(Channel);
        }
    }

    private async Task SeedCursorsAsync(params ChatCursor[] extra)
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.MentionSearch, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = Ts(60),
        });
        context.ChatCursors.AddRange(extra);
        await context.SaveChangesAsync();
    }

    private DistillPipeline CreatePipeline()
    {
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Do<LLMProviderRequest>(_requests.Add), Arg.Any<CancellationToken>())
            .Returns(_ => new LLMProviderResponse { Content = ValidJson, Usage = new LLMUsage { InputTokens = 1, OutputTokens = 1 } });
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        var reader = new SlackChatReader(
            client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), NullLogger<SlackChatReader>.Instance);
        return new DistillPipeline(
            new SourceAccountRepository(_context), new MessageRepository(_context), new LlmUsageRepository(_context), new FakeSourceReader(),
            reader, new ChatCursorRepository(_context), new MessageDistiller(), new BulkRelevanceChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(_context), _protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                NullLogger<MailboxCredentialResolver>.Instance),
            new FixedClock(Now), new FakeLlmProviderFactory { Provider = provider },
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);
    }

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));
}
