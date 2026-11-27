// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SourceAccountPasswordApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string OldPassword = "old-mailbox-secret-4c7a19";
    private const string NewPassword = "new-mailbox-secret-9d03b2";
    private const string PreviousError = "AuthenticationException";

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
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
    }

    [Test]
    public async Task The_new_password_is_stored_encrypted_and_the_answer_is_empty()
    {
        var id = await CreatePasswordAccountAsync();
        var before = await ReadAsync(id);

        var response = await PutPasswordAsync(id, NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var after = await ReadAsync(id);
        after.ProtectedSecret.ShouldNotBe(before.ProtectedSecret);
        after.ProtectedSecret.ShouldNotContain(NewPassword);
        Unprotect(after.ProtectedSecret).ShouldBe(NewPassword);
    }

    [Test]
    public async Task The_password_is_never_trimmed()
    {
        var id = await CreatePasswordAccountAsync();
        const string Padded = "  secret with spaces  ";

        (await PutPasswordAsync(id, Padded)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Unprotect((await ReadAsync(id)).ProtectedSecret).ShouldBe(Padded);
    }

    [Test]
    public async Task Changing_the_password_leaves_the_last_error_and_the_mailbox_position_as_they_are()
    {
        var id = await CreatePasswordAccountAsync();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>()
                .SaveSyncStateAsync(id, uidValidity: 7, lastSeenUid: 42, PreviousError, DateTime.UtcNow, CancellationToken.None);
        }

        var before = await ReadAsync(id);
        (await PutPasswordAsync(id, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await ReadAsync(id);
        after.LastError.ShouldBe(PreviousError);
        after.UidValidity.ShouldBe(7);
        after.LastSeenUid.ShouldBe(42);
        after.LastSyncUtc.ShouldBe(before.LastSyncUtc);
        after.IsEnabled.ShouldBeTrue();
        after.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task An_unknown_account_is_not_found()
    {
        (await PutPasswordAsync(Guid.NewGuid(), NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_microsoft_account_is_a_conflict_and_keeps_its_secret()
    {
        var id = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().AddAsync(
                new SourceAccount
                {
                    Id = id, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Microsoft",
                    Host = MicrosoftMailboxDefaults.ImapHost, Port = MicrosoftMailboxDefaults.ImapPort, UseSsl = true,
                    UserName = "me@outlook.com", ProtectedSecret = "protected-refresh-token", Folder = "INBOX", IsEnabled = true,
                    CreatedUtc = DateTime.UtcNow,
                },
                CancellationToken.None);
        }

        var response = await PutPasswordAsync(id, NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(id)).ProtectedSecret.ShouldBe("protected-refresh-token");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(NewPassword);
    }

    [TestCase("""{ "password": "" }""")]
    [TestCase("""{ "password": "   " }""")]
    [TestCase("""{ "password": null }""")]
    [TestCase("""{ "password": 5 }""")]
    [TestCase("{ }")]
    [TestCase("[]")]
    [TestCase("not json")]
    public async Task A_malformed_or_empty_password_is_refused_and_the_stored_password_stays(string body)
    {
        var id = await CreatePasswordAccountAsync();
        var before = (await ReadAsync(id)).ProtectedSecret;
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await _client.PutAsync($"{AccountsPath}/{id}/password", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(id)).ProtectedSecret.ShouldBe(before);
    }

    [Test]
    public async Task A_password_of_the_longest_allowed_size_is_accepted_and_a_longer_one_is_refused_without_an_echo()
    {
        var id = await CreatePasswordAccountAsync();
        var longest = new string('p', FieldLimits.SecretInputLength);
        var tooLong = NewPassword + new string('p', FieldLimits.SecretInputLength);

        var accepted = await PutPasswordAsync(id, longest);
        var refused = await PutPasswordAsync(id, tooLong);

        accepted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).ShouldNotContain(NewPassword);
        Unprotect((await ReadAsync(id)).ProtectedSecret).ShouldBe(longest);
    }

    [Test]
    public async Task Neither_password_appears_in_any_response_or_log_line()
    {
        var id = await CreatePasswordAccountAsync();
        var responses = new List<string>();
        foreach (var response in new[]
                 {
                     await PutPasswordAsync(id, NewPassword),
                     await PutPasswordAsync(Guid.NewGuid(), NewPassword),
                     await PutPasswordAsync(id, NewPassword + new string('x', FieldLimits.SecretInputLength)),
                 })
        {
            responses.Add(await response.Content.ReadAsStringAsync());
        }

        responses.Add(await _client.GetStringAsync(AccountsPath));
        var stored = (await ReadAsync(id)).ProtectedSecret;

        foreach (var text in responses.Concat(_factory.Logs.AllText))
        {
            text.ShouldNotContain(NewPassword);
            text.ShouldNotContain(OldPassword);
            text.ShouldNotContain(stored);
        }
    }

    [Test]
    public async Task A_change_without_the_request_header_is_refused_by_the_request_guard()
    {
        var id = await CreatePasswordAccountAsync();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PutAsJsonAsync($"{AccountsPath}/{id}/password", new { password = NewPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Unprotect((await ReadAsync(id)).ProtectedSecret).ShouldBe(OldPassword);
    }

    [Test]
    public async Task A_slack_account_has_no_password_and_answers_409()
    {
        var slack = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
            UserName = "anna", ProtectedSecret = "protected", IsEnabled = true, CreatedUtc = DateTime.UtcNow, ExternalTeamId = "T0TEAM01",
            ExternalUserId = "U0SELF01",
        };
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(slack);
            await context.SaveChangesAsync();
        }

        (await PutPasswordAsync(slack.Id, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == slack.Id)).ProtectedSecret.ShouldBe("protected");
    }

    private async Task<Guid> CreatePasswordAccountAsync()
    {
        var response = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Private", host = "imap.password-change.example", port = 993, useSsl = true,
            userName = "me@password-change.example", password = OldPassword,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private Task<HttpResponseMessage> PutPasswordAsync(Guid id, string password) =>
        _client.PutAsJsonAsync($"{AccountsPath}/{id}/password", new { password });

    private async Task<SourceAccount> ReadAsync(Guid id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DistillDbContext>();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private string Unprotect(string protectedSecret) =>
        _factory.Services.GetRequiredService<ISecretProtector>().Unprotect(protectedSecret);
}
