// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The sign-in halt through the real routes: the third rejected password of a mailbox answers the halt, the next test does not
/// reach the mail server, and only the owner's release (session and request guard header needed; 404 for an unknown account, 409
/// for a mailbox that is not halted) lets exactly one more test through.
/// </summary>
[TestFixture]
public class SignInHaltApiTests
{
    private const string AccountsPath = "/api/source-accounts";

    private FakeSourceConnectionTester _tester = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tester = new FakeSourceConnectionTester { Result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed) };
        _factory = new DistillApiFactory(services => services.AddSingleton<ISourceConnectionTester>(_tester));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static string ReleasePath(Guid id) => $"{AccountsPath}/{id}/sign-in-halt/release";

    private async Task<Guid> CreateMailboxAsync()
    {
        var created = await _client.PostAsJsonAsync(AccountsPath, new
        {
            displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName = "me", password = "a-mailbox-password",
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await created.Content.ReadFromJsonAsync<Guid>();
    }

    private async Task<SourceConnectionTestKind> TestAsync(Guid mailbox)
    {
        var answer = await _client.PostAsync($"{AccountsPath}/{mailbox}/test", null);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        return Enum.Parse<SourceConnectionTestKind>(body.RootElement.GetProperty("kind").GetString()!);
    }

    [Test]
    public async Task Without_a_session_the_release_is_401_and_without_the_request_guard_header_403()
    {
        using var anonymous = _factory.CreateGuardedClient();
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await anonymous.PostAsync(ReleasePath(Guid.NewGuid()), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await unguarded.PostAsync(ReleasePath(Guid.NewGuid()), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task An_unknown_account_is_404_and_a_mailbox_that_is_not_halted_409()
    {
        var mailbox = await CreateMailboxAsync();
        await TestAsync(mailbox);

        (await _client.PostAsync(ReleasePath(Guid.NewGuid()), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PostAsync(ReleasePath(mailbox), null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_third_rejected_password_halts_until_the_owner_releases_exactly_one_more_try()
    {
        var mailbox = await CreateMailboxAsync();

        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.SignInHalted);
        _tester.Forget();

        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.SignInHalted);
        _tester.TestedAccountIds.ShouldBeEmpty();

        (await _client.PostAsync(ReleasePath(mailbox), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.AuthenticationFailed);
        (await TestAsync(mailbox)).ShouldBe(SourceConnectionTestKind.SignInHalted);
        _tester.TestedAccountIds.ShouldBe([mailbox]);
    }
}
