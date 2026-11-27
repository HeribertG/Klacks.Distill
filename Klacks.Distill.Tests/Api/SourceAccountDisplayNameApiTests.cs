// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SourceAccountDisplayNameApiTests
{
    private const string JsonMediaType = "application/json";
    private const string HostileName = "Sometimes-marker-4e1a";
    private const string SecretMarker = "secret-marker-7c2d";
    private const string OriginalName = "Original";
    private const string NewName = "Renamed account";
    private const string NotesPath = "/api/notes";
    private const string AccountsPath = "/api/source-accounts";
    private const int NoteLifetimeDays = 30;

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

    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession)]
    public async Task Every_kind_of_account_is_renamed_and_the_list_shows_the_new_name(SourceKind kind, SourceAuthKind authKind)
    {
        var id = await SeedAsync(kind, authKind);

        var response = await Put(id, $"{{\"displayName\":\"{NewName}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var listed = JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("displayName").GetString().ShouldBe(NewName);
    }

    [Test]
    public async Task The_note_list_shows_the_new_name_because_a_note_resolves_the_name_from_the_account()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        await SeedNoteAsync(id);

        (await Put(id, $"{{\"displayName\":\"{NewName}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = JsonDocument.Parse(await _client.GetStringAsync(NotesPath)).RootElement.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("sourceAccountName").GetString().ShouldBe(NewName);
    }

    [Test]
    public async Task The_new_name_is_never_written_to_the_log()
    {
        const string Marker = "log-marker-name-91c3";
        var id = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);

        (await Put(id, $"{{\"displayName\":\"{Marker}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(Marker, StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public async Task The_name_is_trimmed_and_cleaned_like_on_create()
    {
        var id = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);

        var response = await Put(id, "{\"displayName\":\"  Mail\\u0001 and\\nchat\\t \"}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe("Mail and chat");
    }

    [Test]
    public async Task A_name_of_the_maximum_length_is_accepted()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        var longest = new string('n', FieldLimits.NameLength);

        (await Put(id, $"{{\"displayName\":\"{longest}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(longest);
    }

    [TestCase("{\"displayName\":\"\"}")]
    [TestCase("{\"displayName\":\"   \"}")]
    [TestCase("{\"displayName\":\"\\u0001\\u0002\"}")]
    [TestCase("{\"displayName\":null}")]
    [TestCase("{}")]
    [TestCase("{\"displayName\":7}")]
    [TestCase("{\"displayName\":\"" + HostileName + "\",\"extra\":1")]
    public async Task An_empty_or_malformed_name_is_a_bad_request_that_does_not_echo_the_input_and_changes_nothing(string body)
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);

        var response = await Put(id, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileName);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(OriginalName);
    }

    [Test]
    public async Task A_name_over_the_limit_is_a_bad_request_that_does_not_echo_the_name_and_changes_nothing()
    {
        var id = await SeedAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken);
        var tooLong = HostileName + new string('n', FieldLimits.NameLength);

        var response = await Put(id, $"{{\"displayName\":\"{tooLong}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(HostileName);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(OriginalName);
    }

    [Test]
    public async Task An_unknown_account_is_not_found()
    {
        await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);

        var response = await Put(Guid.NewGuid(), $"{{\"displayName\":\"{NewName}\"}}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(OriginalName);
    }

    [Test]
    public async Task Without_a_session_the_answer_is_401_and_nothing_changes()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        using var anonymous = _factory.CreateGuardedClient();

        var response = await anonymous.PutAsync(
            $"{AccountsPath}/{id}/display-name", new StringContent($"{{\"displayName\":\"{NewName}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(OriginalName);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused_with_403()
    {
        var id = await SeedAsync(SourceKind.Imap, SourceAuthKind.Password);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PutAsync(
            $"{AccountsPath}/{id}/display-name", new StringContent($"{{\"displayName\":\"{NewName}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).DisplayName.ShouldBe(OriginalName);
    }

    [Test]
    public async Task The_rename_writes_only_the_name_and_leaves_every_other_column_as_it_is()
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

        (await Put(id, $"{{\"displayName\":\"{NewName}\"}}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        stored.DisplayName.ShouldBe(NewName);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
        stored.IncludeBotMessages.ShouldBeFalse();
        stored.IsEnabled.ShouldBeFalse();
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe("SignInRequired");
        stored.ProtectedSecret.ShouldBe(SecretMarker);
        stored.Host.ShouldBe("h");
        stored.UserName.ShouldBe("u");
    }

    private Task<HttpResponseMessage> Put(Guid id, string body) =>
        _client.PutAsync($"{AccountsPath}/{id}/display-name", new StringContent(body, Encoding.UTF8, JsonMediaType));

    private static async Task<Guid> SeedAsync(SourceKind kind, SourceAuthKind authKind)
    {
        var slack = kind == SourceKind.Slack;
        var telegram = kind == SourceKind.Telegram;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind, DisplayName = OriginalName, Host = "h", UserName = "u",
            ProtectedSecret = SecretMarker, IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            ExternalTeamId = slack ? "T0TEAM01" : null,
            ExternalUserId = slack ? "U0SELF01" : telegram ? "111111" : null,
            TelegramApiId = telegram ? 12345 : null,
            ProcessingMode = telegram ? SourceProcessingMode.NotifyOnly : SourceProcessingMode.Distill,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static async Task SeedNoteAsync(Guid accountId)
    {
        var now = DateTime.UtcNow;
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = "7:1", Platform = MessagePlatform.Mail, SenderName = "S",
            SenderAddress = "s@example.org", Subject = "Sub", ReceivedUtc = now, State = ProcessingState.Distilled, CreatedUtc = now,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
            Language = "en", Kind = NoteKind.Notification, CreatedUtc = now, ExpiresUtc = now.AddDays(NoteLifetimeDays),
        });
        await context.SaveChangesAsync();
    }
}
