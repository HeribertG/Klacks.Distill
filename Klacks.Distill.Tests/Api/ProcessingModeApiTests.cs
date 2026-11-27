// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class ProcessingModeApiTests
{
    private const string JsonMediaType = "application/json";
    private const string HostileName = "Sometimes-marker-4e1a";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_slack_account_switches_to_notify_only_and_the_list_shows_it_while_stored_references_keep_their_flag()
    {
        var slack = await SeedAsync(SourceKind.Slack);
        await SeedRefAsync(slack);

        var response = await Put(slack, "{\"mode\":\"NotifyOnly\",\"notifyPreviewEnabled\":false}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var listed = JsonDocument.Parse(await _client.GetStringAsync("/api/source-accounts")).RootElement.EnumerateArray().Single();
        listed.GetProperty("processingMode").GetString().ShouldBe("NotifyOnly");
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        (await context.MessageRefs.SingleAsync()).ExcludedFromAi.ShouldBeFalse();
    }

    [Test]
    public async Task A_missing_preview_switch_keeps_the_stored_one()
    {
        var slack = await SeedAsync(SourceKind.Slack);
        (await Put(slack, "{\"mode\":\"NotifyOnly\",\"notifyPreviewEnabled\":false}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await Put(slack, "{\"mode\":\"Distill\"}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.SingleAsync();
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_bot_switch_is_stored_listed_and_kept_when_it_is_left_out()
    {
        var slack = await SeedAsync(SourceKind.Slack);

        (await Put(slack, "{\"mode\":\"Distill\",\"includeBotMessages\":false}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var listed = JsonDocument.Parse(await _client.GetStringAsync("/api/source-accounts")).RootElement.EnumerateArray().Single();
        listed.GetProperty("includeBotMessages").GetBoolean().ShouldBeFalse();

        (await Put(slack, "{\"mode\":\"NotifyOnly\",\"notifyPreviewEnabled\":false}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.SourceAccounts.SingleAsync()).IncludeBotMessages.ShouldBeFalse();
        }

        (await Put(slack, "{\"mode\":\"NotifyOnly\",\"includeBotMessages\":true}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var context = TestDatabase.CreateContext())
        {
            var stored = await context.SourceAccounts.SingleAsync();
            stored.IncludeBotMessages.ShouldBeTrue();
            stored.NotifyPreviewEnabled.ShouldBeFalse();
        }
    }

    [Test]
    public async Task The_bot_switch_on_a_mail_account_is_a_conflict_that_changes_nothing()
    {
        var mail = await SeedAsync(SourceKind.Imap);

        (await Put(mail, "{\"mode\":\"Distill\",\"includeBotMessages\":false}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).IncludeBotMessages.ShouldBeTrue();
    }

    [TestCase("{\"mode\":\"Distill\",\"includeBotMessages\":\"" + HostileName + "\"}")]
    [TestCase("{\"mode\":\"Distill\",\"includeBotMessages\":1}")]
    public async Task A_malformed_bot_switch_is_a_bad_request_that_does_not_echo_the_input(string body)
    {
        var slack = await SeedAsync(SourceKind.Slack);

        var response = await Put(slack, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileName);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).IncludeBotMessages.ShouldBeTrue();
    }

    [TestCase("{\"mode\":\"" + HostileName + "\"}")]
    [TestCase("{\"mode\":7}")]
    [TestCase("{\"mode\":-1}")]
    [TestCase("{}")]
    [TestCase("{\"mode\":null}")]
    [TestCase("{\"mode\":\"Distill\",\"notifyPreviewEnabled\":\"yes\"}")]
    public async Task A_malformed_mode_is_a_bad_request_that_does_not_echo_the_input(string body)
    {
        var slack = await SeedAsync(SourceKind.Slack);

        var response = await Put(slack, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileName);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    [Test]
    public async Task The_number_of_a_defined_mode_is_accepted_like_every_enum_of_this_api()
    {
        var slack = await SeedAsync(SourceKind.Slack);

        (await Put(slack, "{\"mode\":1}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task A_mail_account_is_a_conflict_and_an_unknown_one_not_found()
    {
        var mail = await SeedAsync(SourceKind.Imap);

        (await Put(mail, "{\"mode\":\"NotifyOnly\"}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Put(mail, "{\"mode\":\"Distill\"}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Put(Guid.NewGuid(), "{\"mode\":\"NotifyOnly\"}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused()
    {
        var slack = await SeedAsync(SourceKind.Slack);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PutAsync(
            $"/api/source-accounts/{slack}/processing-mode", new StringContent("{\"mode\":\"NotifyOnly\"}", Encoding.UTF8, JsonMediaType));

        response.IsSuccessStatusCode.ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    private Task<HttpResponseMessage> Put(Guid id, string body) =>
        _client.PutAsync($"/api/source-accounts/{id}/processing-mode", new StringContent(body, Encoding.UTF8, JsonMediaType));

    private static async Task<Guid> SeedAsync(SourceKind kind)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = kind == SourceKind.Slack ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
            DisplayName = "A", Host = "h", UserName = "u", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            ExternalTeamId = kind == SourceKind.Slack ? "T0TEAM01" : null, ExternalUserId = kind == SourceKind.Slack ? "U0SELF01" : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static async Task SeedRefAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = "D0CONV01:1.000001", Platform = MessagePlatform.Slack,
            ReceivedUtc = DateTime.UtcNow, State = ProcessingState.Distilled, CreatedUtc = DateTime.UtcNow, ChatContext = ChatContext.DirectMessage,
        });
        await context.SaveChangesAsync();
    }
}
