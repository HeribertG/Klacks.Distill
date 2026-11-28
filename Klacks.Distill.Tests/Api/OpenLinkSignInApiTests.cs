// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The open-link sign-in through the real routes, with Microsoft and the mail server faked: start, complete, the stored secret, the
/// account state in the list, and no token in any answer or log line.
/// </summary>
[TestFixture]
public class OpenLinkSignInApiTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string OldRefreshToken = "api-old-refresh-marker-aa11";
    private const string GraphRefreshToken = "api-graph-refresh-marker-bb22";
    private const string GraphAccessToken = "api-graph-access-marker-cc33";
    private const string ImapAccessToken = "api-imap-access-marker-dd44";
    private const string DeviceCode = "api-device-code-marker-ee55";
    private const string UserCode = "USERCODE9";
    private const string VerificationUri = "https://microsoft.com/devicelogin";
    private const int IntervalSeconds = 5;
    private const int ExpiresInSeconds = 900;
    private const int TokenLifetimeSeconds = 3600;

    private static readonly DateTimeOffset Start = new(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);

    private FakeMicrosoftTokenClient _tokens = null!;
    private FakeSourceConnectionTester _tester = null!;
    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tokens = new FakeMicrosoftTokenClient();
        _tester = new FakeSourceConnectionTester();
        _time = new AdjustableTimeProvider(Start);
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<IMicrosoftTokenClient>(_tokens);
            services.AddSingleton<ISourceConnectionTester>(_tester);
            services.AddSingleton<TimeProvider>(_time);
            services.Configure<MicrosoftSignInOptions>(options => options.ClientId = ClientId);
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Setting_up_open_links_stores_the_proven_sign_in_and_shows_the_state_in_the_list()
    {
        var accountId = await SeedMicrosoftAccountAsync();
        _tokens.DeviceCode = new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds);
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(GraphAccessToken, GraphRefreshToken, TokenLifetimeSeconds)));
        _tokens.RefreshResult = MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(ImapAccessToken, null, TokenLifetimeSeconds));
        _tester.Result = SourceConnectionTestResult.Connected(1);
        var bodies = new List<string>();

        var start = await _client.PostAsync($"/api/microsoft-sign-ins/accounts/{accountId}/open-links", null);
        bodies.Add(await start.Content.ReadAsStringAsync());
        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        _tokens.OpenLinkStartCount.ShouldBe(1);
        _tokens.StartCount.ShouldBe(0);
        var started = JsonDocument.Parse(bodies[0]).RootElement;
        started.GetProperty("userCode").GetString().ShouldBe(UserCode);
        started.GetProperty("verificationUri").GetString().ShouldBe(VerificationUri);
        var signInId = started.GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));

        var complete = await _client.PostAsync($"/api/microsoft-sign-ins/{signInId}/complete", null);
        bodies.Add(await complete.Content.ReadAsStringAsync());
        var list = await _client.GetStringAsync("/api/source-accounts");
        bodies.Add(list);

        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        var completed = JsonDocument.Parse(bodies[1]).RootElement;
        completed.GetProperty("openLinksEnabled").GetBoolean().ShouldBeTrue();
        completed.GetProperty("renewed").GetBoolean().ShouldBeTrue();
        completed.GetProperty("accountId").GetGuid().ShouldBe(accountId);
        JsonDocument.Parse(list).RootElement.EnumerateArray().Single().GetProperty("mailOpenLinkState").GetString().ShouldBe("Enabled");
        _tokens.RefreshedTokens.ShouldBe([GraphRefreshToken]);
        _tester.ReceivedHosts.ShouldBe(["outlook.office365.com"]);
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        await using var check = TestDatabase.CreateContext();
        protector.Unprotect((await check.SourceAccounts.SingleAsync()).ProtectedSecret).ShouldBe(GraphRefreshToken);
        var leak = SecretLeakScan.FindLeak(
            [("refresh", OldRefreshToken), ("refresh", GraphRefreshToken), ("access", GraphAccessToken), ("access", ImapAccessToken), ("device", DeviceCode)],
            [("user code", UserCode), ("mailbox address", "me@hotmail.com")],
            bodies,
            _factory.Logs.Entries);
        leak.ShouldBeNull();
    }

    [Test]
    public async Task A_mailbox_that_needs_a_new_sign_in_answers_424_and_microsoft_is_not_asked()
    {
        var accountId = await SeedMicrosoftAccountAsync(needsSignIn: true);
        _tokens.DeviceCode = new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds);

        var start = await _client.PostAsync($"/api/microsoft-sign-ins/accounts/{accountId}/open-links", null);

        start.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        _tokens.OpenLinkStartCount.ShouldBe(0);
        _tokens.StartCount.ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_that_cannot_be_proven_answers_422_and_keeps_the_old_secret()
    {
        var accountId = await SeedMicrosoftAccountAsync();
        _tokens.DeviceCode = new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds);
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(GraphAccessToken, GraphRefreshToken, TokenLifetimeSeconds)));
        _tokens.RefreshResult = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);
        var start = await _client.PostAsync($"/api/microsoft-sign-ins/accounts/{accountId}/open-links", null);
        var signInId = JsonDocument.Parse(await start.Content.ReadAsStringAsync()).RootElement.GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));

        var complete = await _client.PostAsync($"/api/microsoft-sign-ins/{signInId}/complete", null);

        complete.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        JsonDocument.Parse(await complete.Content.ReadAsStringAsync()).RootElement.GetProperty("kind").GetString().ShouldBe("OpenLinksNotVerified");
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        protector.Unprotect(stored.ProtectedSecret).ShouldBe(OldRefreshToken);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NotSetUp);
        (await _client.PostAsync($"/api/microsoft-sign-ins/{signInId}/complete", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<Guid> SeedMicrosoftAccountAsync(bool needsSignIn = false)
    {
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Hotmail",
            Host = "outlook.office365.com", Port = 993, UseSsl = true, UserName = "me@hotmail.com", Folder = "INBOX", IsEnabled = true,
            ProtectedSecret = protector.Protect(OldRefreshToken), NeedsSignIn = needsSignIn, CreatedUtc = _time.GetUtcNow().UtcDateTime,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }
}
