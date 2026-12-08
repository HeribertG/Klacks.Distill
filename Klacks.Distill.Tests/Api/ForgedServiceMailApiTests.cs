// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Graph;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Through the real application: a note of a forged service mail shows no open action in the list and its open-link route refuses
/// with NoOpenLink (422) before any outside call; the same mail with a verified verdict still offers the link on request. A forged
/// reference keeps no Message-ID (the database refuses one), so the Gmail case, whose builder offers the mailbox start page also
/// without an id, keeps the block itself under test. The list
/// carries the verdict fields; the filter <c>service</c> narrows the counts to verified notes and refuses any other value (also another
/// spelling of a key) with its field name, never echoing it.
/// </summary>
[TestFixture]
public class ForgedServiceMailApiTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string RefreshToken = "forged-refresh-marker-5656";

    private static readonly DateTime Now = DateTime.UtcNow;

    private FakeMicrosoftTokenClient _tokens = null!;
    private FakeGraphHttpHandler _graph = null!;
    private DistillApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tokens = new FakeMicrosoftTokenClient();
        _graph = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer());
    }

    [TearDown]
    public void TearDown()
    {
        _factory?.Dispose();
        _graph?.Dispose();
    }

    [Test]
    public async Task A_forged_service_note_offers_no_open_action_in_the_list_and_the_route_refuses_it()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(ServiceAuthenticity.Failed);

        var item = await SingleListItemAsync(client);
        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        item.GetProperty("openUrl").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("openVia").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("openLinkKind").ValueKind.ShouldBe(JsonValueKind.Null);
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("kind").GetString().ShouldBe("NoOpenLink");
        _graph.Uris.ShouldBeEmpty();
        _tokens.GraphRefreshedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task A_forged_gmail_note_without_a_message_id_gets_no_mailbox_link_either()
    {
        var client = await StartAsync();
        var noteId = await SeedAsync(ServiceAuthenticity.Failed, gmail: true);

        var item = await SingleListItemAsync(client);
        var response = await client.PostAsync($"/api/notes/{noteId}/open-link", null);

        item.GetProperty("openUrl").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("openLinkKind").ValueKind.ShouldBe(JsonValueKind.Null);
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task The_same_gmail_mail_verified_offers_its_link()
    {
        var client = await StartAsync();
        await SeedAsync(ServiceAuthenticity.Verified, gmail: true);

        (await SingleListItemAsync(client)).GetProperty("openLinkKind").GetString().ShouldBe("Search");
    }

    [Test]
    public async Task The_same_mail_verified_still_offers_its_link_on_request()
    {
        var client = await StartAsync();
        await SeedAsync(ServiceAuthenticity.Verified);

        (await SingleListItemAsync(client)).GetProperty("openVia").GetString().ShouldBe("OnRequest");
    }

    [Test]
    public async Task The_list_item_carries_key_name_and_authenticity()
    {
        var client = await StartAsync();
        await SeedAsync(ServiceAuthenticity.Failed);

        var item = await SingleListItemAsync(client);

        item.GetProperty("serviceKey").GetString().ShouldBe(KnownServices.GitHubKey);
        item.GetProperty("serviceName").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("serviceEntryUrl").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("serviceAuthenticity").GetString().ShouldBe("Failed");
    }

    [TestCase(ServiceAuthenticity.Verified, 1)]
    [TestCase(ServiceAuthenticity.Failed, 0)]
    public async Task The_counts_narrow_to_verified_notes_of_the_service(ServiceAuthenticity authenticity, int open)
    {
        var client = await StartAsync();
        await SeedAsync(authenticity);

        var counts = JsonDocument.Parse(await client.GetStringAsync($"/api/notes/counts?service={KnownServices.GitHubKey}")).RootElement;

        counts.GetProperty("open").GetInt32().ShouldBe(open);
    }

    [Test]
    public async Task The_service_filter_lists_only_the_verified_notes_of_that_service()
    {
        var client = await StartAsync();
        await SeedAsync(ServiceAuthenticity.Verified, serviceKey: KnownServices.LinkedInKey);
        await SeedAsync(ServiceAuthenticity.Failed, serviceKey: KnownServices.LinkedInKey);
        await SeedAsync(ServiceAuthenticity.Verified, serviceKey: KnownServices.RedditKey);
        await SeedAsync(ServiceAuthenticity.Verified);

        var body = await client.GetStringAsync($"/api/notes?state=All&service={KnownServices.LinkedInKey}");
        var item = JsonDocument.Parse(body).RootElement.GetProperty("items").EnumerateArray().Single();

        item.GetProperty("serviceKey").GetString().ShouldBe(KnownServices.LinkedInKey);
        item.GetProperty("serviceName").GetString().ShouldBe("LinkedIn");
        item.GetProperty("serviceEntryUrl").GetString().ShouldBe(KnownServices.LinkedInEntryUrl);
        item.GetProperty("serviceAuthenticity").GetString().ShouldBe("Verified");
    }

    [Test]
    public async Task The_service_key_of_a_social_service_in_another_spelling_is_refused_without_echo()
    {
        var client = await StartAsync();

        var response = await client.GetAsync("/api/notes?service=LinkedIn");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(body).RootElement.GetProperty("errors").TryGetProperty("Service", out _).ShouldBeTrue();
        body.ShouldNotContain("LinkedIn");
    }

    [TestCase("/api/notes?service=gitlab-marker-4e1a")]
    [TestCase("/api/notes/counts?service=gitlab-marker-4e1a")]
    [TestCase("/api/notes?service=GitHub")]
    public async Task An_unknown_service_key_is_refused_with_its_field_name_and_without_echo(string path)
    {
        var client = await StartAsync();

        var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(body).RootElement.GetProperty("errors").TryGetProperty("Service", out _).ShouldBeTrue();
        body.ShouldNotContain("gitlab-marker-4e1a");
    }

    [Test]
    public async Task Mark_shown_done_refuses_an_unknown_service_in_its_filter_without_echo()
    {
        var client = await StartAsync();
        var request = new
        {
            filter = new { state = "Open", service = "gitlab-marker-4e1a" },
            count = 1,
            listedAtUtc = "2026-11-29T08:00:00Z",
            digest = "0123456789abcdef0123456789abcdef",
        };

        var response = await client.PostAsync("/api/notes/done", JsonContent.Create(request));
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(body).RootElement.GetProperty("errors").TryGetProperty("Filter.Service", out _).ShouldBeTrue();
        body.ShouldNotContain("gitlab-marker-4e1a");
    }

    private static async Task<JsonElement> SingleListItemAsync(HttpClient client)
    {
        var body = await client.GetStringAsync("/api/notes?state=All");
        return JsonDocument.Parse(body).RootElement.GetProperty("items").EnumerateArray().Single().Clone();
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

    private async Task<Guid> SeedAsync(ServiceAuthenticity authenticity, bool gmail = false, string serviceKey = KnownServices.GitHubKey)
    {
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = gmail ? SourceAuthKind.Password : SourceAuthKind.MicrosoftOAuth,
            DisplayName = "Mail", Host = gmail ? "imap.gmail.com" : "outlook.office365.com", Port = 993, UseSsl = true,
            UserName = gmail ? "me@gmail.com" : "me@hotmail.com", Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = protector.Protect(RefreshToken), MailOpenLinkState = MailOpenLinkState.Enabled, CreatedUtc = Now,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "7:42", Platform = MessagePlatform.Mail, ReceivedUtc = Now,
            State = ProcessingState.Distilled, CreatedUtc = Now,
            InternetMessageId = authenticity == ServiceAuthenticity.Failed ? null : "<forged-api-marker@example.org>",
            ServiceKey = serviceKey, ServiceAuthenticity = authenticity, SenderAddress = "notifications@github.com",
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(messageRef);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageRef.Id, Topic = "T", Gist = "G", Importance = 3, Reason = "R", Language = "en",
            CreatedUtc = Now, ExpiresUtc = Now.AddDays(PipelineDefaults.NoteRetentionDays),
        });
        await context.SaveChangesAsync();
        return messageRef.Id;
    }
}
