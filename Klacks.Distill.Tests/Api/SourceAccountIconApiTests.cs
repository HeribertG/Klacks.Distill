// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SourceAccountIconApiTests
{
    private const string JsonMediaType = "application/json";
    private const string HostileKey = "Sometimes-marker-4e1a";
    private const string AccountsPath = "/api/source-accounts";
    private const string SlackAccountsPath = "/api/slack-accounts";
    private const string SlackToken = "xoxp-1111-2222-token-marker-5f6a";
    private const string SecretMarker = "secret-marker-7c2d";
    private const string OriginalName = "Original";
    private const string MailAt = "mail-at";
    private const string ChatDots = "chat-dots";
    private const string NetworkFeed = "network-feed";

    private FakeSlackTokenVerifier _verifier = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier = new FakeSlackTokenVerifier();
        _factory = new DistillApiFactory(services => services.AddSingleton<ISlackTokenVerifier>(_verifier));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier.Result = SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity);
        _verifier.ResultFor = null;
    }

    [TestCase("mail-at")]
    [TestCase("mail-unread")]
    [TestCase("mail-envelope")]
    [TestCase("mail-alert")]
    [TestCase("chat-lines")]
    [TestCase("chat-dots")]
    [TestCase("chat-smile")]
    [TestCase("network-professional")]
    [TestCase("network-forum")]
    [TestCase("network-community")]
    [TestCase("network-video")]
    [TestCase("network-feed")]
    public async Task Each_of_the_twelve_keys_is_accepted_stored_and_listed(string key)
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);

        var response = await Put(id, $"{{\"iconKey\":\"{key}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        (await StoredKeyAsync(id)).ShouldBe(key);
        (await ListedKeyAsync()).GetString().ShouldBe(key);
    }

    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    public async Task Every_kind_of_account_takes_a_key_and_a_null_clears_it(SourceKind kind, SourceAuthKind authKind)
    {
        var id = await SeedAsync(kind, authKind);

        (await Put(id, $"{{\"iconKey\":\"{ChatDots}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListedKeyAsync()).GetString().ShouldBe(ChatDots);

        (await Put(id, "{\"iconKey\":null}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredKeyAsync(id)).ShouldBeNull();
        (await ListedKeyAsync()).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("{}")]
    [TestCase("{\"icon\":\"mail-at\"}")]
    [TestCase("{\"iconkeys\":null}")]
    public async Task A_body_without_the_property_is_a_bad_request_and_does_not_clear_the_icon(string body)
    {
        var id = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);
        await SetStoredKeyAsync(id, MailAt);

        var response = await Put(id, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StoredKeyAsync(id)).ShouldBe(MailAt);
    }

    [TestCase("\"" + HostileKey + "\"")]
    [TestCase("\"Mail-At\"")]
    [TestCase("\"mail-at \"")]
    [TestCase("\" mail-at\"")]
    [TestCase("\"MAIL-AT\"")]
    [TestCase("\"\"")]
    [TestCase("7")]
    [TestCase("true")]
    [TestCase("[\"mail-at\"]")]
    public async Task An_unknown_or_malformed_key_is_a_bad_request_that_does_not_echo_it_and_changes_nothing(string value)
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        await SetStoredKeyAsync(id, ChatDots);

        var response = await Put(id, $"{{\"iconKey\":{value}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(HostileKey);
        text.ShouldNotContain("Mail-At", Case.Sensitive);
        (await StoredKeyAsync(id)).ShouldBe(ChatDots);
    }

    [Test]
    public async Task An_unknown_account_is_not_found()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);

        (await Put(Guid.NewGuid(), $"{{\"iconKey\":\"{MailAt}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Put(Guid.NewGuid(), "{\"iconKey\":null}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await StoredKeyAsync(id)).ShouldBeNull();
    }

    [Test]
    public async Task Without_a_session_the_answer_is_401_and_nothing_changes()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        using var anonymous = _factory.CreateGuardedClient();

        var response = await anonymous.PutAsync(
            $"{AccountsPath}/{id}/icon", new StringContent($"{{\"iconKey\":\"{MailAt}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StoredKeyAsync(id)).ShouldBeNull();
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused_with_403()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PutAsync(
            $"{AccountsPath}/{id}/icon", new StringContent($"{{\"iconKey\":\"{MailAt}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await StoredKeyAsync(id)).ShouldBeNull();
    }

    [Test]
    public async Task The_icon_write_changes_only_the_icon_column()
    {
        var id = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(account => account.Id == id).ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.ProcessingMode, SourceProcessingMode.NotifyOnly)
                .SetProperty(account => account.NotifyPreviewEnabled, false)
                .SetProperty(account => account.IncludeBotMessages, false)
                .SetProperty(account => account.IsEnabled, false)
                .SetProperty(account => account.NeedsSignIn, true)
                .SetProperty(account => account.LastError, "SignInRequired"));
        }

        (await Put(id, $"{{\"iconKey\":\"{NetworkFeed}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        stored.DisplayName.ShouldBe(OriginalName);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
        stored.IncludeBotMessages.ShouldBeFalse();
        stored.IsEnabled.ShouldBeFalse();
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe("SignInRequired");
        stored.ProtectedSecret.ShouldBe(SecretMarker);
        (await StoredKeyAsync(id)).ShouldBe(NetworkFeed);
    }

    [Test]
    public async Task The_rename_leaves_the_icon_as_it_is()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        await SetStoredKeyAsync(id, MailAt);

        (await _client.PutAsJsonAsync($"{AccountsPath}/{id}/display-name", new { displayName = "Renamed" })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        (await StoredKeyAsync(id)).ShouldBe(MailAt);
    }

    [Test]
    public async Task A_stored_key_that_is_no_longer_allowed_is_listed_as_null_and_does_not_break_the_list()
    {
        var known = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        var removed = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);
        await SetStoredKeyAsync(known, MailAt);
        await SetStoredKeyAsync(removed, "retired-key");

        var response = await _client.GetAsync(AccountsPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var accounts = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateArray().ToList();
        accounts.Count.ShouldBe(2);
        accounts.Single(account => account.GetProperty("id").GetGuid() == known).GetProperty("iconKey").GetString().ShouldBe(MailAt);
        accounts.Single(account => account.GetProperty("id").GetGuid() == removed).GetProperty("iconKey").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_new_mailbox_account_stores_the_key_and_one_without_a_key_has_none()
    {
        var withKey = await _client.PostAsJsonAsync(AccountsPath, NewMailbox("a@example.org", MailAt));
        var withNull = await _client.PostAsJsonAsync(AccountsPath, NewMailbox("b@example.org", null));
        var without = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName = "c@example.org", password = "pw",
        });

        withKey.StatusCode.ShouldBe(HttpStatusCode.OK);
        withNull.StatusCode.ShouldBe(HttpStatusCode.OK);
        without.StatusCode.ShouldBe(HttpStatusCode.OK);
        var keyed = await withKey.Content.ReadFromJsonAsync<Guid>();
        (await StoredKeyAsync(keyed)).ShouldBe(MailAt);
        (await StoredKeyAsync(await withNull.Content.ReadFromJsonAsync<Guid>())).ShouldBeNull();
        (await StoredKeyAsync(await without.Content.ReadFromJsonAsync<Guid>())).ShouldBeNull();
        var listed = JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray()
            .Single(account => account.GetProperty("id").GetGuid() == keyed);
        listed.GetProperty("iconKey").GetString().ShouldBe(MailAt);
    }

    [Test]
    public async Task An_unknown_key_on_a_mailbox_create_is_a_bad_request_that_creates_nothing_and_does_not_echo_it()
    {
        var response = await _client.PostAsJsonAsync(AccountsPath, NewMailbox("a@example.org", HostileKey));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileKey);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_new_slack_account_stores_the_key()
    {
        var response = await _client.PostAsJsonAsync(SlackAccountsPath, new { userToken = SlackToken, iconKey = ChatDots });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        (await StoredKeyAsync(id)).ShouldBe(ChatDots);
        (await ListedKeyAsync()).GetString().ShouldBe(ChatDots);
    }

    [Test]
    public async Task A_new_slack_account_without_a_key_has_none()
    {
        var response = await _client.PostAsJsonAsync(SlackAccountsPath, new { userToken = SlackToken });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ListedKeyAsync()).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task An_unknown_key_on_a_slack_create_is_a_bad_request_and_slack_is_not_asked()
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsJsonAsync(SlackAccountsPath, new { userToken = SlackToken, iconKey = HostileKey });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileKey);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    private static object NewMailbox(string userName, string? iconKey) => new
    {
        displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName, password = "pw", iconKey,
    };

    private Task<HttpResponseMessage> Put(Guid id, string body) =>
        _client.PutAsync($"{AccountsPath}/{id}/icon", new StringContent(body, Encoding.UTF8, JsonMediaType));

    private async Task<JsonElement> ListedKeyAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray().Single().GetProperty("iconKey").Clone();

    private static async Task<string?> StoredKeyAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database
            .SqlQuery<string?>($"SELECT icon_key AS \"Value\" FROM source_account WHERE id = {id}")
            .SingleAsync();
    }

    private static async Task SetStoredKeyAsync(Guid id, string? key)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE source_account SET icon_key = {key} WHERE id = {id}");
    }

    private static async Task<Guid> SeedAsync(SourceKind kind, SourceAuthKind authKind)
    {
        var slack = kind == SourceKind.Slack;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind, DisplayName = OriginalName, Host = "h",
            UserName = slack ? "u" : $"u{Guid.NewGuid():N}@example.org", ProtectedSecret = SecretMarker, IsEnabled = true,
            CreatedUtc = DateTime.UtcNow,
            ExternalTeamId = slack ? "T0TEAM01" : null, ExternalUserId = slack ? "U0SELF01" : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }
}
