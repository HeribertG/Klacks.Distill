// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// PUT /api/source-accounts/{id}/connection (owner finding F20, 2026-12-10): the answer says whether the settings were stored and what
/// the test with them found; the stored password stays unless a new one is sent, and no password shows up in an answer or a log line.
/// </summary>
[TestFixture]
public class SourceAccountConnectionApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string StoredPassword = "stored-mailbox-secret-61c2";
    private const string NewPassword = "new-mailbox-secret-2b8e";
    private const string OldHost = "imap.connection-change.example";
    private const string NewHost = "imap.mail.connection-change.example";
    private const string UserName = "me@connection-change.example";
    private const string SavedProperty = "saved";
    private const string TestProperty = "test";
    private const string KindProperty = "kind";
    private const int MessageCount = 3;
    private const int PlainPort = 143;

    private FakeSourceConnectionTester _tester = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _tester = new FakeSourceConnectionTester();
        _factory = new DistillApiFactory(services => services.AddSingleton<ISourceConnectionTester>(_tester));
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
        _tester.Forget();
        _tester.Result = SourceConnectionTestResult.Connected(MessageCount);
    }

    [Test]
    public async Task A_connected_test_on_the_stored_server_keeps_the_stored_password()
    {
        var id = await CreatePasswordAccountAsync();

        var response = await PutConnectionAsync(id, null, OldHost);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        answer.GetProperty(SavedProperty).GetBoolean().ShouldBeTrue();
        answer.GetProperty(TestProperty).GetProperty(KindProperty).GetString().ShouldBe(nameof(SourceConnectionTestKind.Connected));
        Unprotect((await ReadAsync(id)).ProtectedSecret).ShouldBe(StoredPassword);
        _tester.ReceivedHosts.ShouldBe([OldHost]);
        _tester.ReceivedCredentials.Single().Secret.ShouldBe(StoredPassword);
    }

    [Test]
    public async Task A_new_server_needs_the_password_typed_again()
    {
        var id = await CreatePasswordAccountAsync();

        (await PutConnectionAsync(id, null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _tester.TestedAccountIds.ShouldBeEmpty();

        var response = await PutConnectionAsync(id, NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = await ReadAsync(id);
        stored.Host.ShouldBe(NewHost);
        Unprotect(stored.ProtectedSecret).ShouldBe(NewPassword);
        _tester.ReceivedCredentials.Single().Secret.ShouldBe(NewPassword);
    }

    [Test]
    public async Task A_rejected_password_stores_nothing_and_says_so()
    {
        var id = await CreatePasswordAccountAsync();
        _tester.Result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed);

        var response = await PutConnectionAsync(id, NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        answer.GetProperty(SavedProperty).GetBoolean().ShouldBeFalse();
        answer.GetProperty(TestProperty).GetProperty(KindProperty).GetString().ShouldBe(nameof(SourceConnectionTestKind.AuthenticationFailed));
        var stored = await ReadAsync(id);
        stored.Host.ShouldBe(OldHost);
        Unprotect(stored.ProtectedSecret).ShouldBe(StoredPassword);
    }

    [Test]
    public async Task An_unknown_account_is_not_found_and_a_microsoft_server_is_refused()
    {
        var id = await CreatePasswordAccountAsync();

        (await PutConnectionAsync(Guid.NewGuid(), NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PutConnectionAsync(id, NewPassword, "outlook.office365.com")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _tester.TestedAccountIds.ShouldBeEmpty();
    }

    [Test]
    public async Task A_microsoft_account_is_a_conflict()
    {
        var id = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().AddAsync(
                new SourceAccount
                {
                    Id = id, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Microsoft",
                    Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "me@outlook.com",
                    ProtectedSecret = "protected-refresh-token", Folder = "INBOX", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
                },
                CancellationToken.None);
        }

        (await PutConnectionAsync(id, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_account_list_carries_port_and_encryption_so_the_dialog_starts_from_the_stored_values()
    {
        var response = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Plain", host = OldHost, port = PlainPort, useSsl = false, userName = UserName, password = StoredPassword,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var id = await response.Content.ReadFromJsonAsync<Guid>();

        var list = await _client.GetFromJsonAsync<JsonElement>(AccountsPath);

        var row = list.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id);
        row.GetProperty("port").GetInt32().ShouldBe(PlainPort);
        row.GetProperty("useSsl").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task No_password_appears_in_an_answer_or_a_log_line()
    {
        var id = await CreatePasswordAccountAsync();
        var texts = new List<string>
        {
            await (await PutConnectionAsync(id, NewPassword)).Content.ReadAsStringAsync(),
            await (await PutConnectionAsync(Guid.NewGuid(), NewPassword)).Content.ReadAsStringAsync(),
        };

        foreach (var text in texts.Concat(_factory.Logs.AllText))
        {
            text.ShouldNotContain(NewPassword);
            text.ShouldNotContain(StoredPassword);
        }
    }

    private async Task<Guid> CreatePasswordAccountAsync()
    {
        var response = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Marketing", host = OldHost, port = 993, useSsl = true, userName = UserName, password = StoredPassword,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private Task<HttpResponseMessage> PutConnectionAsync(Guid id, string? password, string host = NewHost) =>
        _client.PutAsJsonAsync($"{AccountsPath}/{id}/connection", new { host, port = 993, useSsl = true, userName = UserName, password });

    private async Task<SourceAccount> ReadAsync(Guid id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DistillDbContext>();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private string Unprotect(string protectedSecret) =>
        _factory.Services.GetRequiredService<ISecretProtector>().Unprotect(protectedSecret);
}
