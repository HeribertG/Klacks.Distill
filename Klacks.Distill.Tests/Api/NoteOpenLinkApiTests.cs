// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class NoteOpenLinkApiTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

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
    public async Task A_telegram_supergroup_note_links_to_the_message_a_private_chat_note_only_starts_the_program_and_a_basic_group_has_none()
    {
        var supergroup = TelegramAccount("111111");
        var privateChat = TelegramAccount("222222");
        var basicGroup = TelegramAccount("333333");
        await SeedAsync(
            (supergroup, TelegramRef(supergroup.Id, "s1234567890:88", ChatContext.Mention)),
            (privateChat, TelegramRef(privateChat.Id, "u123456789:4521", ChatContext.DirectMessage)),
            (basicGroup, TelegramRef(basicGroup.Id, "g42:7", ChatContext.Mention)));

        var items = await ListAsync();

        OpenUrlOf(items, supergroup.Id).GetString().ShouldBe("https://t.me/c/1234567890/88");
        OpenUrlOf(items, privateChat.Id).GetString().ShouldBe("tg://user?id=123456789");
        AssertLink(items, privateChat.Id, "App", "Direct");
        AssertNoLink(items, basicGroup.Id);
    }

    [Test]
    public async Task Each_note_tells_the_kind_of_its_link_and_how_the_ui_gets_it()
    {
        var slack = Account(SourceKind.Slack, "https://example.slack.com/");
        var gmx = MailAccount("imap.gmx.net", "me@gmx.net", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var gmailSearch = MailAccount("imap.gmail.com", "me@gmail.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var gmailMailbox = MailAccount("imap.gmail.com", "you@gmail.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var microsoftEnabled = MailAccount("outlook.office365.com", "me@hotmail.com", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.Enabled);
        var microsoftNotSetUp = MailAccount("outlook.office365.com", "me@outlook.com", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NotSetUp);
        var microsoftNeedsRenewal =
            MailAccount("outlook.office365.com", "me@live.com", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NeedsRenewal);
        var microsoftByPassword = MailAccount("outlook.office365.com", "me@msn.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var microsoftDeclined = MailAccount("outlook.office365.com", "me@contoso.example", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NotSetUp);
        microsoftDeclined.MailOpenLinksDeclined = true;
        var unknown = MailAccount("imap.unknown.example", "me@unknown.example", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var supergroup = TelegramAccount("111111");
        var privateChat = TelegramAccount("222222");
        var basicGroup = TelegramAccount("333333");
        await SeedAsync(
            (slack, Ref(slack.Id, "C0CHAN01:1764230500.000200", null)),
            (gmx, MailRef(gmx.Id, null)),
            (gmailSearch, MailRef(gmailSearch.Id, "<abc.123@mail.example.org>")),
            (gmailMailbox, MailRef(gmailMailbox.Id, null)),
            (microsoftEnabled, MailRef(microsoftEnabled.Id, "<abc.123@mail.example.org>")),
            (microsoftNotSetUp, MailRef(microsoftNotSetUp.Id, "<abc.123@mail.example.org>")),
            (microsoftNeedsRenewal, MailRef(microsoftNeedsRenewal.Id, "<abc.123@mail.example.org>")),
            (microsoftByPassword, MailRef(microsoftByPassword.Id, "<abc.123@mail.example.org>")),
            (microsoftDeclined, MailRef(microsoftDeclined.Id, "<abc.123@mail.example.org>")),
            (unknown, MailRef(unknown.Id, "<abc.123@mail.example.org>")),
            (supergroup, TelegramRef(supergroup.Id, "s1234567890:88", ChatContext.Mention)),
            (privateChat, TelegramRef(privateChat.Id, "u123456789:4521", ChatContext.DirectMessage)),
            (basicGroup, TelegramRef(basicGroup.Id, "g42:7", ChatContext.Mention)));

        var items = await ListAsync();

        AssertLink(items, slack.Id, "Exact", "Direct");
        AssertLink(items, privateChat.Id, "App", "Direct");
        AssertLink(items, supergroup.Id, "Exact", "Direct");
        AssertLink(items, gmx.Id, "Mailbox", "Direct");
        AssertLink(items, gmailSearch.Id, "Search", "Direct");
        AssertLink(items, gmailMailbox.Id, "Mailbox", "Direct");
        AssertLink(items, microsoftEnabled.Id, "Exact", "OnRequest");
        AssertLink(items, microsoftNotSetUp.Id, "Exact", "SetUp");
        AssertLink(items, microsoftNeedsRenewal.Id, "Exact", "SetUp");
        AssertLink(items, microsoftDeclined.Id, "Mailbox", "Direct");
        AssertNoLink(items, microsoftByPassword.Id);
        AssertNoLink(items, unknown.Id);
        AssertNoLink(items, basicGroup.Id);
        OpenUrlOf(items, gmx.Id).GetString().ShouldBe("https://www.gmx.net/mail/");
        OpenUrlOf(items, gmailMailbox.Id).GetString().ShouldBe("https://mail.google.com/mail/u/?authuser=you%40gmail.com");
        OpenUrlOf(items, gmailSearch.Id).GetString().ShouldBe(
            "https://mail.google.com/mail/u/?authuser=me%40gmail.com#search/in%3Aanywhere%20rfc822msgid%3Aabc.123%40mail.example.org");
        OpenUrlOf(items, microsoftEnabled.Id).ValueKind.ShouldBe(JsonValueKind.Null);
        OpenUrlOf(items, microsoftNotSetUp.Id).ValueKind.ShouldBe(JsonValueKind.Null);
        OpenUrlOf(items, microsoftNeedsRenewal.Id).ValueKind.ShouldBe(JsonValueKind.Null);
        OpenUrlOf(items, microsoftDeclined.Id).GetString().ShouldBe("https://outlook.office.com/mail/");
    }

    [Test]
    public async Task The_message_id_never_appears_in_the_list_except_encoded_inside_the_gmail_search_address()
    {
        var gmx = MailAccount("imap.gmx.net", "me@gmx.net", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var unknown = MailAccount("imap.unknown.example", "me@unknown.example", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var gmailUnsafe = MailAccount("imap.gmail.com", "you@gmail.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var gmailSearch = MailAccount("imap.gmail.com", "me@gmail.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        var microsoftEnabled = MailAccount("outlook.office365.com", "me@hotmail.com", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.Enabled);
        var microsoftNotSetUp = MailAccount("outlook.office365.com", "me@outlook.com", SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NotSetUp);
        var microsoftByPassword = MailAccount("outlook.office365.com", "me@msn.com", SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        await SeedAsync(
            (gmx, MailRef(gmx.Id, "<leak-marker-gmx@example.org>")),
            (unknown, MailRef(unknown.Id, "<leak-marker-unknown@example.org>")),
            (gmailUnsafe, MailRef(gmailUnsafe.Id, "<leak-marker-gmail{x}@example.org>")),
            (gmailSearch, MailRef(gmailSearch.Id, "<gmail-marker-search@example.org>")),
            (microsoftEnabled, MailRef(microsoftEnabled.Id, "<leak-marker-ms-on@example.org>")),
            (microsoftNotSetUp, MailRef(microsoftNotSetUp.Id, "<leak-marker-ms-off@example.org>")),
            (microsoftByPassword, MailRef(microsoftByPassword.Id, "<leak-marker-ms-pw@example.org>")));

        var body = await ListBodyAsync();

        body.ShouldNotContain("leak-marker");
        body.ShouldNotContain("<gmail-marker");
        body.ShouldNotContain("gmail-marker-search@");
        body.ShouldNotContain("u003cgmail-marker", Case.Insensitive);
        var items = JsonDocument.Parse(body).RootElement.GetProperty("items").EnumerateArray().ToList();
        foreach (var item in items)
        {
            foreach (var property in item.EnumerateObject().Where(property => property.Name != "openUrl"))
            {
                property.Value.GetRawText().ShouldNotContain("gmail-marker", Case.Insensitive);
            }
        }

        OpenUrlOf(items, gmailSearch.Id).GetString()!.ShouldContain("rfc822msgid%3Agmail-marker-search%40example.org");
    }

    [Test]
    public async Task A_reference_without_a_note_has_no_link_source()
    {
        var gmx = Account(SourceKind.Imap, null);
        gmx.Host = "imap.gmx.net";
        gmx.UserName = "me@gmx.net";
        var withoutNote = Ref(gmx.Id, "7:99", null);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(gmx);
            context.MessageRefs.Add(withoutNote);
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        var sources = await new MessageRepository(check).ListLinkSourcesAsync([withoutNote.Id], CancellationToken.None);

        sources.ShouldBeEmpty();
    }

    private static void AssertLink(List<JsonElement> items, Guid accountId, string kind, string via)
    {
        var item = items.Single(candidate => candidate.GetProperty("sourceAccountId").GetGuid() == accountId);
        item.GetProperty("openLinkKind").GetString().ShouldBe(kind);
        item.GetProperty("openVia").GetString().ShouldBe(via);
    }

    private static void AssertNoLink(List<JsonElement> items, Guid accountId)
    {
        var item = items.Single(candidate => candidate.GetProperty("sourceAccountId").GetGuid() == accountId);
        item.GetProperty("openUrl").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("openLinkKind").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("openVia").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private static SourceAccount MailAccount(string host, string address, SourceAuthKind authKind, MailOpenLinkState state)
    {
        var account = Account(SourceKind.Imap, null);
        account.DisplayName = address;
        account.Host = host;
        account.UserName = address;
        account.AuthKind = authKind;
        account.MailOpenLinkState = state;
        return account;
    }

    private static MessageRef MailRef(Guid accountId, string? internetMessageId)
    {
        var messageRef = Ref(accountId, "7:42", null);
        messageRef.InternetMessageId = internetMessageId;
        return messageRef;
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

    private static async Task<string> ListBodyAsync()
    {
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();
        return await client.GetStringAsync("/api/notes?sort=Received");
    }

    private static async Task<List<JsonElement>> ListAsync() =>
        JsonDocument.Parse(await ListBodyAsync()).RootElement.GetProperty("items").EnumerateArray().ToList();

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
