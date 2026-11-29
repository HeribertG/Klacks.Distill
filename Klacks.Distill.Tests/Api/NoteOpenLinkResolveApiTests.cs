// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Graph;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The resolve route through the real application, with the Microsoft token endpoint faked and Graph answered by a fake primary
/// handler on the real named client: status and kind per case, the request guard, a direct link without any outside call, and no
/// token, Message-ID or link in a log line.
/// </summary>
[TestFixture]
public class NoteOpenLinkResolveApiTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string RefreshToken = "resolve-refresh-marker-1212";
    private const string GraphToken = "resolve-graph-marker-3434";
    private const string MessageId = "<resolve-api-marker@example.org>";
    private const string WebLink = "https://outlook.live.com/owa/?ItemID=AQMk-api-weblink&exvsurl=1&viewmodel=ReadMessageItem";
    private const int TokenLifetimeSeconds = 3600;

    private static readonly DateTime Now = DateTime.UtcNow;

    private FakeMicrosoftTokenClient _tokens = null!;
    private FakeGraphHttpHandler _graph = null!;
    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tokens = new FakeMicrosoftTokenClient();
        _tokens.GraphRefreshResult = MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(GraphToken, null, TokenLifetimeSeconds));
        _graph = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));
    }

    [TearDown]
    public void TearDown()
    {
        _factory?.Dispose();
        _graph?.Dispose();
    }

    [Test]
    public async Task A_resolvable_microsoft_note_answers_the_checked_weblink_and_logs_nothing_of_the_mail()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Location.ShouldBeNull();
        JsonDocument.Parse(body).RootElement.GetProperty("url").GetString().ShouldBe(WebLink);
        JsonDocument.Parse(body).RootElement.GetProperty("linkKind").GetString().ShouldBe("Exact");
        JsonDocument.Parse(body).RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["linkKind", "url"], ignoreOrder: true);
        _graph.Methods.ShouldBe([HttpMethod.Get]);
        _graph.Uris.Single().Host.ShouldBe("graph.microsoft.com");
        _tokens.GraphRefreshedTokens.ShouldBe([RefreshToken]);
        SecretLeakScan.FindLeak(
                [("refresh", RefreshToken), ("graph", GraphToken)],
                [("message id", "resolve-api-marker"), ("link", "AQMk-api-weblink")],
                [body],
                _factory.Logs.Entries)
            .ShouldBeNull();
    }

    [Test]
    public async Task Without_the_request_guard_header_the_route_is_refused()
    {
        await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsync($"/api/notes/{noteId}/open-link", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _graph.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cross_site_request_is_refused()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/notes/{noteId}/open-link");
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _graph.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_rate_limit_answers_429_with_a_capped_retry_after_and_the_next_click_does_not_reach_microsoft()
    {
        _graph = new FakeGraphHttpHandler(HttpStatusCode.TooManyRequests, "{}", TimeSpan.FromSeconds(99999));
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);
        var again = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(3600));
        KindOf(await response.Content.ReadAsStringAsync()).ShouldBe("GraphThrottled");
        again.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        KindOf(await again.Content.ReadAsStringAsync()).ShouldBe("GraphThrottled");
        again.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(1, 3600);
        _graph.Uris.Count.ShouldBe(1);
    }

    [Test]
    public async Task While_graph_refreshes_fail_the_click_after_the_minute_budget_does_not_reach_microsoft_s_login_endpoint()
    {
        _tokens.GraphRefreshResult = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);
        for (var attempt = 0; attempt < MailOpenLinkDefaults.MaxLookupsPerMinute; attempt++)
        {
            (await client.PostAsync($"/api/notes/{noteId}/open-link", null)).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        }

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        KindOf(await response.Content.ReadAsStringAsync()).ShouldBe("GraphThrottled");
        response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(MailOpenLinkDefaults.LookupWindowSeconds));
        _tokens.GraphRefreshedTokens.Count.ShouldBe(MailOpenLinkDefaults.MaxLookupsPerMinute);
        _graph.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_weblink_on_a_foreign_host_answers_502()
    {
        _graph = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer("https://evil.example/owa/?ItemID=x"));
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        KindOf(body).ShouldBe("MicrosoftAnswerRefused");
        body.ShouldNotContain("evil.example");
    }

    [Test]
    public async Task A_webmail_note_answers_its_start_page_without_any_call()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.NotSetUp, authKind: SourceAuthKind.Password, host: "imap.gmx.net", userName: "me@gmx.net");

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.GetProperty("linkKind").GetString().ShouldBe("Mailbox");
        body.GetProperty("url").GetString().ShouldBe("https://www.gmx.net/mail/");
        _graph.Uris.ShouldBeEmpty();
        _tokens.GraphRefreshedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task A_telegram_supergroup_note_answers_its_message_link_without_any_call_and_a_private_chat_note_is_not_a_mail_note()
    {
        var client = await StartAsync();
        var supergroup = await SeedTelegramAsync("s1234567890:88", ChatContext.Mention);
        var privateChat = await SeedTelegramAsync("u123456789:4521", ChatContext.DirectMessage);

        var linked = await client.PostAsync($"/api/notes/{supergroup}/open-link", null);
        var unlinked = await client.PostAsync($"/api/notes/{privateChat}/open-link", null);
        var body = JsonDocument.Parse(await linked.Content.ReadAsStringAsync()).RootElement;

        linked.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.GetProperty("linkKind").GetString().ShouldBe("Exact");
        body.GetProperty("url").GetString().ShouldBe("https://t.me/c/1234567890/88");
        unlinked.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        KindOf(await unlinked.Content.ReadAsStringAsync()).ShouldBe("NotMailNote");
        _graph.Uris.ShouldBeEmpty();
        _tokens.GraphRefreshedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_of_a_deleted_account_is_not_found()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Remove(await context.SourceAccounts.SingleAsync());
            await context.SaveChangesAsync();
        }

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        await ShouldBeNotFoundWithoutDetailAsync(response, noteId);
        _graph.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_rejected_graph_refresh_answers_412_and_leaves_the_mailbox_readable()
    {
        _tokens.GraphRefreshResult = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected);
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.Enabled);

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        KindOf(await response.Content.ReadAsStringAsync()).ShouldBe("OpenLinksNeedRenewal");
        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.SingleAsync();
        account.NeedsSignIn.ShouldBeFalse();
        account.MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        _graph.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task Open_links_that_are_not_set_up_answer_412_with_their_kind_and_microsoft_is_not_asked()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(MailOpenLinkState.NotSetUp);

        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        KindOf(await response.Content.ReadAsStringAsync()).ShouldBe("OpenLinksNotSetUp");
        _tokens.GraphRefreshedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unknown_note_answers_404_without_detail()
    {
        var client = await StartAsync();
        var unknown = Guid.NewGuid();

        var response = await client.PostAsync($"/api/notes/{unknown}/open-link", null);

        await ShouldBeNotFoundWithoutDetailAsync(response, unknown);
        _graph.Uris.ShouldBeEmpty();
    }

    private static string? KindOf(string body) => JsonDocument.Parse(body).RootElement.GetProperty("kind").GetString();

    private static async Task ShouldBeNotFoundWithoutDetailAsync(HttpResponseMessage response, Guid id)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(id.ToString(), Case.Insensitive);
        var root = JsonDocument.Parse(body).RootElement;
        root.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.NotFound);
        root.TryGetProperty("detail", out _).ShouldBeFalse();
        root.TryGetProperty("kind", out _).ShouldBeFalse();
    }

    private async Task<HttpClient> StartAsync()
    {
        var graph = _graph;
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<IMicrosoftTokenClient>(_tokens);
            services.Configure<MicrosoftSignInOptions>(options => options.ClientId = ClientId);
            services.AddHttpClient(GraphApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => graph);
        });
        return await _factory.CreateSignedInClientAsync();
    }

    private async Task<Guid> SeedAsync(
        MailOpenLinkState state,
        SourceAuthKind authKind = SourceAuthKind.MicrosoftOAuth,
        string host = "outlook.office365.com",
        string userName = "me@hotmail.com")
    {
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Mail",
            Host = host, Port = 993, UseSsl = true, UserName = userName, Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = protector.Protect(RefreshToken), MailOpenLinkState = state, CreatedUtc = Now,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "7:42", Platform = MessagePlatform.Mail, ReceivedUtc = Now,
            State = ProcessingState.Distilled, CreatedUtc = Now, InternetMessageId = MessageId,
        };
        await SaveWithNoteAsync(account, messageRef);
        return messageRef.Id;
    }

    private static async Task<Guid> SeedTelegramAsync(string externalId, ChatContext chatContext)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            Host = string.Empty, UserName = "Anna (…42)", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now,
            ProcessingMode = SourceProcessingMode.NotifyOnly, ExternalUserId = Guid.NewGuid().ToString("N"), TelegramApiId = 12345,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = externalId, ReceivedUtc = Now, State = ProcessingState.Distilled,
            CreatedUtc = Now, ChatContext = chatContext, Platform = MessagePlatform.Telegram, ExcludedFromAi = true,
        };
        await SaveWithNoteAsync(account, messageRef);
        return messageRef.Id;
    }

    private static async Task SaveWithNoteAsync(SourceAccount account, MessageRef messageRef)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(messageRef);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageRef.Id, Topic = "T", Gist = "G", Importance = 3, Reason = "R", Language = "en",
            CreatedUtc = Now, ExpiresUtc = Now.AddDays(PipelineDefaults.NoteRetentionDays),
        });
        await context.SaveChangesAsync();
    }
}
