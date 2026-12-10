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
/// The answered switch of an account (PUT …/step-back-when-answered): stored alone, listed, validated like the read switch.
/// </summary>
[TestFixture]
public class SourceAccountStepBackWhenAnsweredApiTests
{
    private const string JsonMediaType = "application/json";
    private const string AccountsPath = "/api/source-accounts";
    private const string OriginalName = "Original";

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
    public async Task The_switch_is_stored_alone_and_the_list_shows_it()
    {
        var id = await SeedAsync(SourceKind.Imap);

        (await Put(id, """{"enabled":false}""")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync(id)).ShouldBeFalse();
        (await ListedAsync()).ShouldBeFalse();
        (await ReadSwitchAsync(id)).ShouldBeTrue();
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.SourceAccounts.AsNoTracking().SingleAsync()).DisplayName.ShouldBe(OriginalName);
        }

        (await Put(id, """{"enabled":true}""")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync(id)).ShouldBeTrue();
        (await ListedAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task An_unknown_account_is_not_found()
    {
        (await Put(Guid.NewGuid(), """{"enabled":false}""")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("{}")]
    [TestCase("""{"enabled":null}""")]
    [TestCase("""{"enabled":"no"}""")]
    [TestCase("not json")]
    [TestCase("null")]
    [TestCase("[]")]
    public async Task A_body_without_a_true_or_false_is_refused_and_nothing_changes(string body)
    {
        var id = await SeedAsync(SourceKind.Imap);

        (await Put(id, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await StoredAsync(id)).ShouldBeTrue();
    }

    [Test]
    public async Task A_body_over_the_settings_limit_is_413_and_nothing_changes()
    {
        var id = await SeedAsync(SourceKind.Imap);
        var body = $"{{\"enabled\":false{new string(' ', SourceAccountRequestLimits.SettingsBodyBytes)}}}";

        (await Put(id, body)).StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);

        (await StoredAsync(id)).ShouldBeTrue();
    }

    [Test]
    public async Task A_chat_account_accepts_the_switch_too()
    {
        var id = await SeedAsync(SourceKind.Slack);

        (await Put(id, """{"enabled":false}""")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync(id)).ShouldBeFalse();
    }

    private Task<HttpResponseMessage> Put(Guid id, string body) =>
        _client.PutAsync($"{AccountsPath}/{id}/step-back-when-answered", new StringContent(body, Encoding.UTF8, JsonMediaType));

    private async Task<bool> ListedAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray().Single()
            .GetProperty("stepBackWhenAnswered").GetBoolean();

    private static async Task<bool> StoredAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database
            .SqlQuery<bool>($"SELECT step_back_when_answered AS \"Value\" FROM source_account WHERE id = {id}")
            .SingleAsync();
    }

    private static async Task<bool> ReadSwitchAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().Where(account => account.Id == id)
            .Select(account => account.StepBackWhenRead).SingleAsync();
    }

    private static async Task<Guid> SeedAsync(SourceKind kind)
    {
        var slack = kind == SourceKind.Slack;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = slack ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
            DisplayName = OriginalName, Host = "h", UserName = slack ? "u" : $"u{Guid.NewGuid():N}@example.org",
            ProtectedSecret = "secret-marker-3e9f", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            ExternalTeamId = slack ? "T0TEAM01" : null, ExternalUserId = slack ? "U0SELF01" : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }
}
