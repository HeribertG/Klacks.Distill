// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class NoteOpenLinkApiTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_slack_note_has_an_open_link_and_a_mail_note_has_none()
    {
        var slack = Account(SourceKind.Slack, "https://example.slack.com/");
        var mail = Account(SourceKind.Imap, null);
        await SeedAsync(
            (slack, Ref(slack.Id, "C0CHAN01:1764230500.000200", "1764230400.123456")),
            (mail, Ref(mail.Id, "7:42", null)));

        var items = await ListAsync();

        OpenUrlOf(items, slack.Id).GetString()
            .ShouldBe("https://example.slack.com/archives/C0CHAN01/p1764230500000200?thread_ts=1764230400.123456&cid=C0CHAN01");
        OpenUrlOf(items, mail.Id).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("https://example.slack.com/archives/x/")]
    [TestCase("https://evil.test/")]
    [TestCase("https://example.slack.com/?next=https://evil.test")]
    public async Task A_tampered_workspace_url_in_the_stored_row_gives_no_link(string tamperedUrl)
    {
        var slack = Account(SourceKind.Slack, tamperedUrl);
        await SeedAsync((slack, Ref(slack.Id, "C0CHAN01:1764230500.000200", null)));

        var items = await ListAsync();

        OpenUrlOf(items, slack.Id).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_notify_only_note_of_a_reference_excluded_from_ai_keeps_its_open_link()
    {
        var slack = Account(SourceKind.Slack, "https://example.slack.com/");
        var excluded = Ref(slack.Id, "D0CONV01:1764230500.000200", null);
        excluded.ExcludedFromAi = true;
        await SeedAsync((slack, excluded));

        var items = await ListAsync();

        OpenUrlOf(items, slack.Id).GetString().ShouldBe("https://example.slack.com/archives/D0CONV01/p1764230500000200");
    }

    [Test]
    public async Task A_telegram_supergroup_note_links_to_the_message_and_a_private_chat_note_has_no_link()
    {
        var supergroup = TelegramAccount("111111");
        var privateChat = TelegramAccount("222222");
        await SeedAsync(
            (supergroup, TelegramRef(supergroup.Id, "s1234567890:88", ChatContext.Mention)),
            (privateChat, TelegramRef(privateChat.Id, "u123456789:4521", ChatContext.DirectMessage)));

        var items = await ListAsync();

        OpenUrlOf(items, supergroup.Id).GetString().ShouldBe("https://t.me/c/1234567890/88");
        OpenUrlOf(items, privateChat.Id).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private static SourceAccount TelegramAccount(string telegramUserId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
        Host = string.Empty, UserName = "Anna (…42)", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now,
        ProcessingMode = SourceProcessingMode.NotifyOnly, ExternalUserId = telegramUserId, TelegramApiId = 12345,
    };

    private static MessageRef TelegramRef(Guid accountId, string externalId, ChatContext context) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, ReceivedUtc = Now, State = ProcessingState.Distilled,
        CreatedUtc = Now, ChatContext = context, Platform = MessagePlatform.Telegram, ExcludedFromAi = true,
    };

    private static async Task<List<JsonElement>> ListAsync()
    {
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();
        return JsonDocument.Parse(await client.GetStringAsync("/api/notes?sort=Received")).RootElement.GetProperty("items").EnumerateArray().ToList();
    }

    private static JsonElement OpenUrlOf(List<JsonElement> items, Guid accountId) =>
        items.Single(item => item.GetProperty("sourceAccountId").GetGuid() == accountId).GetProperty("openUrl");

    private static async Task SeedAsync(params (SourceAccount Account, MessageRef Ref)[] rows)
    {
        await using var context = TestDatabase.CreateContext();
        foreach (var (account, messageRef) in rows)
        {
            context.SourceAccounts.Add(account);
            context.MessageRefs.Add(messageRef);
            context.MessageNotes.Add(Note(messageRef.Id));
        }

        await context.SaveChangesAsync();
    }

    private static SourceAccount Account(SourceKind kind, string? workspaceUrl) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, AuthKind = kind == SourceKind.Slack ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
        DisplayName = kind.ToString(), Host = "h" + Guid.NewGuid().ToString("N"), UserName = "u", ProtectedSecret = "x", IsEnabled = true,
        CreatedUtc = Now, SlackWorkspaceUrl = workspaceUrl, ExternalTeamId = kind == SourceKind.Slack ? "T0TEAM01" : null,
        ExternalUserId = kind == SourceKind.Slack ? "U0SELF01" : null,
    };

    private static MessageRef Ref(Guid accountId, string externalId, string? threadTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, ReceivedUtc = Now, State = ProcessingState.Distilled,
        CreatedUtc = Now, ChatThreadTs = threadTs,
        ChatContext = externalId.Contains('.') ? (threadTs is null ? ChatContext.DirectMessage : ChatContext.ThreadReply) : null,
        Platform = externalId.Contains('.') ? MessagePlatform.Slack : MessagePlatform.Mail,
    };

    private static MessageNote Note(Guid messageRefId) => new()
    {
        Id = Guid.NewGuid(), MessageRefId = messageRefId, Topic = "T", Gist = "G", Importance = 3, Reason = "R", Language = "en",
        CreatedUtc = Now, ExpiresUtc = Now.AddDays(1),
    };
}
