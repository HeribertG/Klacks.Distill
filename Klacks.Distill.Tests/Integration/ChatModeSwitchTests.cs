// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A change of the processing mode, the preview switch or the account itself while a pass runs takes effect for the next message of
/// the same pass: the account's values are read again before every model call and every template note.
/// </summary>
[TestFixture]
public class ChatModeSwitchTests
{
    private const string Conversation = "D0CONV01";
    private const string FirstText = "first-text-marker-1a2b";
    private const string SecondText = "second-text-marker-3c4d";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private FakeChatSourceReader _chatReader = null!;
    private FakeSourceReader _mailReader = null!;
    private FakeDistiller _distiller = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _logs = new LogCapture();
        _chatReader = new FakeChatSourceReader();
        _mailReader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _chatReader.MessagesByAccount[SlackAccount] = [Chat(1, FirstText), Chat(2, SecondText)];
    }

    [Test]
    public async Task A_switch_to_notify_only_between_two_messages_keeps_the_second_from_the_model_and_gives_it_the_template()
    {
        await SeedAsync(SourceProcessingMode.Distill, previewEnabled: true);

        var result = await RunAsync(() => SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true));

        _distiller.DistilledExternalIds.ShouldBe([ExternalId(1)]);
        result.Distilled.ShouldBe(1);
        result.Notified.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var second = await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(2));
        second.ExcludedFromAi.ShouldBeTrue();
        (await check.MessageNotes.SingleAsync(note => note.MessageRefId == second.Id)).WithoutAi.ShouldBeTrue();
    }

    [Test]
    public async Task The_preview_switched_off_between_two_messages_keeps_the_text_out_of_the_second_note()
    {
        await SeedAsync(SourceProcessingMode.NotifyOnly, previewEnabled: true);

        await RunAsync(() => SetModeAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false));

        await using var check = TestDatabase.CreateContext();
        var gists = await check.MessageNotes.Select(note => note.Gist).ToListAsync();
        gists.Count.ShouldBe(2);
        gists.ShouldContain(gist => gist.Contains(FirstText));
        gists.ShouldAllBe(gist => !gist.Contains(SecondText));
        _distiller.DistilledExternalIds.ShouldBeEmpty();
    }

    [Test]
    public async Task Bot_messages_switched_off_between_two_messages_keep_the_second_bot_message_out_and_people_still_arrive()
    {
        await SeedAsync(SourceProcessingMode.Distill, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] =
        [
            Chat(1, FirstText) with { IsFromBot = true, SenderName = "CI Bot", SenderAddress = "B0APP001" },
            Chat(2, SecondText) with { IsFromBot = true, SenderName = "CI Bot", SenderAddress = "B0APP001" },
            Chat(3, "from a person"),
        ];

        await RunAsync(() => SetModeAsync(SourceProcessingMode.Distill, previewEnabled: true, includeBotMessages: false));

        _distiller.DistilledExternalIds.ShouldBe([ExternalId(1), ExternalId(3)]);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.Select(message => message.ExternalId).ToListAsync()).ShouldBe([ExternalId(1), ExternalId(3)], ignoreOrder: true);
    }

    [Test]
    public async Task A_reference_stores_whether_a_bot_or_an_app_sent_the_message_also_when_the_bot_is_named_like_a_person()
    {
        await SeedAsync(SourceProcessingMode.Distill, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] =
        [
            Chat(1, FirstText) with { IsFromBot = true, SenderName = "Anna", SenderAddress = "U0APPBOT" },
            Chat(2, SecondText),
        ];

        await RunAsync(() => Task.CompletedTask);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(1))).SenderIsBot.ShouldBeTrue();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == ExternalId(2))).SenderIsBot.ShouldBeFalse();
    }

    [Test]
    public async Task Bot_messages_switched_off_after_the_read_keep_a_bot_context_line_out_of_the_prompt_of_a_person_message()
    {
        const string BotContext = "bot-context-marker-5e6f";
        const string BotName = "Deploy Robot";
        const string PersonContext = "person-context-marker-7a8b";
        await SeedAsync(SourceProcessingMode.Distill, previewEnabled: true);
        _chatReader.MessagesByAccount[SlackAccount] =
        [
            Chat(1, FirstText),
            Chat(3, SecondText) with
            {
                Context =
                [
                    new ChatContextLine(ExternalId(2), BotName, BotContext, IsFromBot: true),
                    new ChatContextLine(ExternalId(1), "Anna", PersonContext),
                ],
            },
        ];

        await RunAsync(() => SetModeAsync(SourceProcessingMode.Distill, previewEnabled: true, includeBotMessages: false));

        var prompt = ChatDistillerPrompt.UserText(_distiller.Messages.Single(message => message.ExternalId == ExternalId(3)));
        prompt.ShouldContain(PersonContext);
        prompt.ShouldNotContain(BotContext);
        prompt.ShouldNotContain(BotName);
    }

    [Test]
    public async Task An_account_deleted_during_its_pass_stops_without_an_error_and_the_other_accounts_are_read()
    {
        await SeedAsync(SourceProcessingMode.Distill, previewEnabled: true);
        _mailReader.MessagesByAccount[MailAccount] = [new SourceMessage(
            10, $"{FakeSourceReader.UidValidity}:10", "Anna", "anna@example.org", "Subject", Now, "Body", false, MessagePlatform.Mail)];

        var result = await RunAsync(async () =>
        {
            await using var context = TestDatabase.CreateContext();
            (await new SourceAccountRepository(context).RemoveAsync(SlackAccount, CancellationToken.None)).ShouldBeTrue();
        });

        _distiller.DistilledExternalIds.ShouldNotContain(ExternalId(2));
        _mailReader.ReadAccountIds.ShouldBe([MailAccount]);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == MailAccount)).LastError.ShouldBeNull();
        (await check.SourceAccounts.AnyAsync(account => account.Id == SlackAccount)).ShouldBeFalse();
        result.Failed.ShouldBe(0);
        _logs.AllText.ShouldAllBe(line => !line.Contains("could not be processed") && !line.Contains("could not be stored"));
    }

    private async Task<PipelineRunResult> RunAsync(Func<Task> betweenMessages)
    {
        var interceptor = new AfterNoteInterceptor(betweenMessages);
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options);
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), _mailReader, _chatReader,
            new ChatCursorRepository(context), _distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(context), _protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                NullLogger<MailboxCredentialResolver>.Instance),
            new FixedClock(Now), new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            new CapturingLogger<DistillPipeline>(_logs));
        var result = await pipeline.RunOnceAsync(CancellationToken.None);
        interceptor.Fired.ShouldBeTrue();
        return result;
    }

    private async Task SeedAsync(SourceProcessingMode mode, bool previewEnabled)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(
            new SourceAccount
            {
                Id = MailAccount, Kind = SourceKind.Imap, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true,
                UserName = "user", ProtectedSecret = _protector.Protect("mailbox-secret"), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
            },
            new SourceAccount
            {
                Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
                Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect("xoxp-1111-2222-token"),
                IsEnabled = true, CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01", ProcessingMode = mode,
                NotifyPreviewEnabled = previewEnabled,
            });
        await context.SaveChangesAsync();
    }

    private static async Task SetModeAsync(SourceProcessingMode mode, bool previewEnabled, bool includeBotMessages = true)
    {
        await using var context = TestDatabase.CreateContext();
        (await new SourceAccountRepository(context).SaveProcessingModeAsync(
                SlackAccount, mode, previewEnabled, includeBotMessages, CancellationToken.None))
            .ShouldBeTrue();
    }

    private static string ExternalId(int sequence) => ChatMessageId.Build(Conversation, $"1795766400.00000{sequence}");

    private static SourceMessage Chat(int sequence, string text) => new(
        0, ExternalId(sequence), "Anna", "U0ANNA01", "Anna", Now.AddMinutes(sequence), text, false, MessagePlatform.Slack,
        ChatContext.DirectMessage, []);
}
