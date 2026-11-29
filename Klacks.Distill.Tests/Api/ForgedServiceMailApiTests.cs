// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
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
/// with NoOpenLink (422) before any outside call; the same mail with a verified verdict still offers the link on request. The list
/// carries the verdict fields.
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
    public async Task The_same_mail_verified_still_offers_its_link_on_request()
    {
        var client = await StartAsync();
        await SeedAsync(ServiceAuthenticity.Verified);

        (await SingleListItemAsync(client)).GetProperty("openVia").GetString().ShouldBe("OnRequest");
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

    private async Task<Guid> SeedAsync(ServiceAuthenticity authenticity)
    {
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Mail",
            Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "me@hotmail.com", Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = protector.Protect(RefreshToken), MailOpenLinkState = MailOpenLinkState.Enabled, CreatedUtc = Now,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "7:42", Platform = MessagePlatform.Mail, ReceivedUtc = Now,
            State = ProcessingState.Distilled, CreatedUtc = Now, InternetMessageId = "<forged-api-marker@example.org>",
            ServiceKey = KnownServices.GitHubKey, ServiceAuthenticity = authenticity, SenderAddress = "notifications@github.com",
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
