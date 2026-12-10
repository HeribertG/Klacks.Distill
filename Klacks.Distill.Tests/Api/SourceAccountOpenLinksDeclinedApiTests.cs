// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// PUT /api/source-accounts/{id}/open-links-declined stores the owner's "do not ask again" for the open links in Outlook of a
/// Microsoft mailbox, alone, and the account list shows it.
/// </summary>
[TestFixture]
public class SourceAccountOpenLinksDeclinedApiTests
{
    private const string JsonMediaType = "application/json";
    private const string AccountsPath = "/api/source-accounts";

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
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
    public async Task The_choice_is_stored_alone_and_the_list_shows_it()
    {
        var id = await SeedAsync(SourceAuthKind.MicrosoftOAuth);

        (await Put(id, """{"declined":true}""")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync(id)).ShouldBeTrue();
        (await ListedAsync()).ShouldBeTrue();
        await using (var context = TestDatabase.CreateContext())
        {
            var stored = await context.SourceAccounts.AsNoTracking().SingleAsync();
            stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NotSetUp);
            stored.ProtectedSecret.ShouldBe("secret-marker-5b1c");
        }

        (await Put(id, """{"declined":false}""")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync(id)).ShouldBeFalse();
        (await ListedAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task A_password_mailbox_is_refused_and_nothing_changes()
    {
        var id = await SeedAsync(SourceAuthKind.Password);

        (await Put(id, """{"declined":true}""")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await StoredAsync(id)).ShouldBeFalse();
    }

    [Test]
    public async Task An_unknown_account_is_not_found()
    {
        (await Put(Guid.NewGuid(), """{"declined":true}""")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("{}")]
    [TestCase("""{"declined":null}""")]
    [TestCase("""{"declined":"yes"}""")]
    [TestCase("not json")]
    [TestCase("null")]
    public async Task A_body_without_a_true_or_false_is_refused_and_nothing_changes(string body)
    {
        var id = await SeedAsync(SourceAuthKind.MicrosoftOAuth);

        (await Put(id, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await StoredAsync(id)).ShouldBeFalse();
    }

    [Test]
    public async Task A_body_over_the_settings_limit_is_413_and_nothing_changes()
    {
        var id = await SeedAsync(SourceAuthKind.MicrosoftOAuth);
        var body = $"{{\"declined\":true{new string(' ', SourceAccountRequestLimits.SettingsBodyBytes)}}}";

        (await Put(id, body)).StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);

        (await StoredAsync(id)).ShouldBeFalse();
    }

    private Task<HttpResponseMessage> Put(Guid id, string body) =>
        _client.PutAsync($"{AccountsPath}/{id}/open-links-declined", new StringContent(body, Encoding.UTF8, JsonMediaType));

    private async Task<bool> ListedAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray().Single()
            .GetProperty("mailOpenLinksDeclined").GetBoolean();

    private static async Task<bool> StoredAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database
            .SqlQuery<bool>($"SELECT mail_open_links_declined AS \"Value\" FROM source_account WHERE id = {id}")
            .SingleAsync();
    }

    private static async Task<Guid> SeedAsync(SourceAuthKind authKind)
    {
        var microsoft = authKind == SourceAuthKind.MicrosoftOAuth;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Main Email",
            Host = microsoft ? "outlook.office365.com" : "imap.example.org", Port = 993, UseSsl = true,
            UserName = $"u{Guid.NewGuid():N}@hotmail.com", ProtectedSecret = "secret-marker-5b1c", Folder = "INBOX",
            IsEnabled = true, CreatedUtc = DateTime.UtcNow,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }
}
