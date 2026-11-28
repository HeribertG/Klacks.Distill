// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The Microsoft sign-in through the real application (request guard, controller, mediator, handlers, repository, test database)
/// with a fake token client, a fake mail server check and an adjustable clock. Nothing contacts Microsoft or a mail server.
/// </summary>
[TestFixture]
public class MicrosoftSignInApiTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string DeviceCodeValue = "device-code-marker-9a1b";
    private const string UserCode = "USERCODE7";
    private const string VerificationUri = "https://microsoft.com/devicelogin";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string RotatedRefreshToken = "rotated-refresh-marker-6a7b";
    private const string RenewedRefreshToken = "renewed-refresh-marker-8d9e";
    private const string MailboxPassword = "mailbox-secret-5d41402a";
    private const string DisplayName = "Outlook";
    private const string MailboxAddress = "someone@outlook.com";
    private const string MicrosoftHost = "outlook.office365.com";
    private const string IconKey = "mail-unread";
    private const string UnknownIconKey = "Sometimes-marker-4e1a";
    private const string StartPath = "/api/microsoft-sign-ins";
    private const string AccountsPath = "/api/source-accounts";
    private const string SameOrigin = "same-origin";
    private const int ExpiresInSeconds = 900;
    private const int IntervalSeconds = 5;
    private const int MessageCount = 3;
    private const int Capacity = 3;

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
    private static readonly string[] StartProperties = ["signInId", "userCode", "verificationUri", "expiresUtc", "intervalSeconds"];
    private static readonly string[] CompletedProperties = ["accountId", "renewed", "mailboxVerified", "openLinksEnabled"];

    private FakeMicrosoftTokenClient _tokens = null!;
    private FakeSourceConnectionTester _tester = null!;
    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private List<string> _bodies = null!;
    private List<string> _startBodies = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _tokens = new FakeMicrosoftTokenClient
        {
            DeviceCode = new MicrosoftDeviceCode(DeviceCodeValue, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds),
        };
        _tester = new FakeSourceConnectionTester { Result = SourceConnectionTestResult.Connected(MessageCount) };
        _time = new AdjustableTimeProvider(Start);
        _bodies = [];
        _startBodies = [];
        await UseFactoryAsync(ClientId);
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Without_a_client_id_the_start_is_a_conflict_and_microsoft_is_not_asked()
    {
        _client.Dispose();
        _factory.Dispose();
        await UseFactoryAsync(string.Empty);

        var response = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _tokens.StartCount.ShouldBe(0);
    }

    [TestCase("", MailboxAddress)]
    [TestCase("   ", MailboxAddress)]
    [TestCase(DisplayName, "")]
    [TestCase(DisplayName, "   ")]
    [TestCase(DisplayName, "not-an-address")]
    [TestCase(DisplayName, "two@@outlook.com")]
    [TestCase(DisplayName, "spa ce@outlook.com")]
    [TestCase(DisplayName, "control\u0001char@outlook.com")]
    [TestCase(DisplayName, "new\nline@outlook.com")]
    public async Task Invalid_input_is_a_bad_request_and_microsoft_is_not_asked(string displayName, string mailboxAddress)
    {
        var response = await PostAsync(StartPath, new { displayName, mailboxAddress });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _tokens.StartCount.ShouldBe(0);
    }

    [Test]
    public async Task Input_longer_than_the_field_limits_is_a_bad_request_and_microsoft_is_not_asked()
    {
        var tooLongName = new string('n', FieldLimits.NameLength + 1);
        var tooLongAddress = new string('a', FieldLimits.NameLength) + "@outlook.com";

        var name = await PostAsync(StartPath, new { displayName = tooLongName, mailboxAddress = MailboxAddress });
        var address = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = tooLongAddress });
        var atLimit = await PostAsync(
            StartPath,
            new { displayName = new string('n', FieldLimits.NameLength), mailboxAddress = MailboxAddress });

        name.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        address.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        atLimit.StatusCode.ShouldBe(HttpStatusCode.OK);
        _tokens.StartCount.ShouldBe(1);
    }

    [Test]
    public async Task A_start_without_a_usable_json_body_is_refused_and_microsoft_is_not_asked()
    {
        using var empty = new StringContent(string.Empty, System.Text.Encoding.UTF8, MediaTypeNames.Application.Json);

        var emptyJson = await _client.PostAsync(StartPath, empty);
        var noContentType = await PostAsync(StartPath);

        emptyJson.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        noContentType.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        _tokens.StartCount.ShouldBe(0);
    }

    [Test]
    public async Task An_id_that_is_not_a_guid_is_not_found_and_microsoft_is_not_asked()
    {
        var renew = await PostAsync($"{StartPath}/accounts/not-a-guid");
        var complete = await PostAsync($"{StartPath}/not-a-guid/complete");

        renew.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        complete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _tokens.StartCount.ShouldBe(0);
        _tokens.PolledDeviceCodes.ShouldBeEmpty();
    }

    [TestCase(StartPath, true)]
    [TestCase($"{StartPath}/accounts/00000000-0000-0000-0000-000000000001", false)]
    [TestCase($"{StartPath}/00000000-0000-0000-0000-000000000001/complete", false)]
    public async Task A_write_without_the_request_header_is_forbidden_and_microsoft_is_not_asked(string path, bool withBody)
    {
        using var unguarded = _factory.CreateClient();

        var response = withBody
            ? await unguarded.PostAsJsonAsync(path, new { displayName = DisplayName, mailboxAddress = MailboxAddress })
            : await unguarded.PostAsync(path, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _tokens.StartCount.ShouldBe(0);
        _tokens.PolledDeviceCodes.ShouldBeEmpty();
    }

    [TestCase(StartPath, true)]
    [TestCase($"{StartPath}/accounts/00000000-0000-0000-0000-000000000001", false)]
    [TestCase($"{StartPath}/00000000-0000-0000-0000-000000000001/complete", false)]
    public async Task A_write_the_browser_marks_cross_site_is_forbidden_even_with_the_request_header(string path, bool withBody)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);
        if (withBody)
        {
            request.Content = JsonContent.Create(new { displayName = DisplayName, mailboxAddress = MailboxAddress });
        }

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        _tokens.StartCount.ShouldBe(0);
        _tokens.PolledDeviceCodes.ShouldBeEmpty();
    }

    [Test]
    public async Task A_write_from_the_same_origin_with_the_request_header_is_accepted()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, StartPath)
        {
            Content = JsonContent.Create(new { displayName = DisplayName, mailboxAddress = MailboxAddress }),
        };
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, SameOrigin);

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_sign_in_creates_a_microsoft_account_and_no_code_or_token_leaks()
    {
        var started = await StartNewAsync();
        var signInId = started.GetProperty("signInId").GetGuid();

        var tooEarly = await CompleteAsync(signInId);
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Pending));
        var waiting = await CompleteAsync(signInId);
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        var done = await CompleteAsync(signInId);
        var completed = JsonDocument.Parse(_bodies[^1]).RootElement;
        var accountId = completed.GetProperty("accountId").GetGuid();
        var again = await CompleteAsync(signInId);

        started.EnumerateObject().Select(property => property.Name).ShouldBe(StartProperties, ignoreOrder: true);
        started.GetProperty("userCode").GetString().ShouldBe(UserCode);
        started.GetProperty("verificationUri").GetString().ShouldBe(VerificationUri);
        started.GetProperty("intervalSeconds").GetInt32().ShouldBe(IntervalSeconds);
        started.GetProperty("expiresUtc").GetDateTime().ShouldBe(Start.UtcDateTime.AddSeconds(ExpiresInSeconds));
        tooEarly.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        waiting.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        done.StatusCode.ShouldBe(HttpStatusCode.Created);
        completed.EnumerateObject().Select(property => property.Name).ShouldBe(CompletedProperties, ignoreOrder: true);
        completed.GetProperty("renewed").GetBoolean().ShouldBeFalse();
        completed.GetProperty("mailboxVerified").GetBoolean().ShouldBeTrue();
        completed.GetProperty("openLinksEnabled").GetBoolean().ShouldBeFalse();
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _tokens.PolledDeviceCodes.ShouldBe([DeviceCodeValue, DeviceCodeValue]);

        var account = await AccountAsync(accountId);
        account.GetProperty("authKind").GetString().ShouldBe("MicrosoftOAuth");
        account.GetProperty("displayName").GetString().ShouldBe(DisplayName);
        account.GetProperty("host").GetString().ShouldBe(MicrosoftHost);
        account.GetProperty("userName").GetString().ShouldBe(MailboxAddress);
        account.GetProperty("folder").GetString().ShouldBe("INBOX");
        account.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        var protectedSecret = await StoredSecretAsync(accountId);
        Unprotect(protectedSecret).ShouldBe(RefreshToken);
        _tester.ReceivedCredentials.Single().IsAccessToken.ShouldBeTrue();
        _tester.ReceivedCredentials.Single().Secret.ShouldBe(AccessToken);
        _tester.ReceivedHosts.ShouldBe([MicrosoftHost]);
        var everything = Everything();
        everything.ShouldNotContain(DeviceCodeValue);
        everything.ShouldNotContain(AccessToken);
        everything.ShouldNotContain(RefreshToken);
        everything.ShouldNotContain(protectedSecret);
        everything.ShouldNotContain(UserCode);
        everything.ShouldNotContain(VerificationUri);
        _factory.Logs.Messages.ShouldContain(message => message.Contains("created source account", StringComparison.Ordinal));
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(MailboxAddress, StringComparison.OrdinalIgnoreCase));
        _startBodies.Single().ShouldContain(UserCode);
        _startBodies.Single().ShouldContain(VerificationUri);
        _startBodies.Single().ShouldNotContain(DeviceCodeValue);
    }

    [Test]
    public async Task A_key_given_at_the_start_is_carried_to_the_account_created_when_the_sign_in_completes()
    {
        var response = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress, iconKey = IconKey });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var signInId = JsonDocument.Parse(_bodies[^1]).RootElement.GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));

        var done = await CompleteAsync(signInId);

        done.StatusCode.ShouldBe(HttpStatusCode.Created);
        var accountId = JsonDocument.Parse(_bodies[^1]).RootElement.GetProperty("accountId").GetGuid();
        (await AccountAsync(accountId)).GetProperty("iconKey").GetString().ShouldBe(IconKey);
    }

    [Test]
    public async Task A_sign_in_without_a_key_creates_an_account_without_one_and_a_renewal_keeps_the_stored_key()
    {
        var accountId = await SignInAsync(RefreshToken);
        (await AccountAsync(accountId)).GetProperty("iconKey").ValueKind.ShouldBe(JsonValueKind.Null);
        var put = await _client.PutAsJsonAsync($"{AccountsPath}/{accountId}/icon", new { iconKey = IconKey });
        put.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var renewId = (await RenewAsync(accountId)).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RenewedRefreshToken)));
        (await CompleteAsync(renewId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await AccountAsync(accountId)).GetProperty("iconKey").GetString().ShouldBe(IconKey);
    }

    [Test]
    public async Task An_unknown_key_at_the_start_is_a_bad_request_that_does_not_echo_it_and_microsoft_is_not_asked()
    {
        var response = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress, iconKey = UnknownIconKey });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(UnknownIconKey);
        _tokens.StartCount.ShouldBe(0);
        (await _client.GetStringAsync(AccountsPath)).ShouldBe("[]");
    }

    [Test]
    public async Task The_connection_test_uses_a_fresh_access_token_and_stores_the_rotated_refresh_token()
    {
        var accountId = await SignInAsync(RefreshToken);
        _tester.Forget();
        _tokens.RefreshResult = MicrosoftTokenRefreshResult.Refreshed(new MicrosoftTokens(AccessToken, RotatedRefreshToken));

        var result = await TestConnectionAsync(accountId);

        result.GetProperty("kind").GetString().ShouldBe("Connected");
        _tokens.RefreshedTokens.ShouldBe([RefreshToken]);
        _tester.ReceivedCredentials.Single().IsAccessToken.ShouldBeTrue();
        _tester.ReceivedCredentials.Single().Secret.ShouldBe(AccessToken);
        Unprotect(await StoredSecretAsync(accountId)).ShouldBe(RotatedRefreshToken);
        var everything = Everything();
        everything.ShouldNotContain(AccessToken);
        everything.ShouldNotContain(RefreshToken);
        everything.ShouldNotContain(RotatedRefreshToken);
    }

    [Test]
    public async Task A_rejected_refresh_is_visible_other_accounts_keep_working_and_a_new_sign_in_keeps_references_and_notes()
    {
        var microsoftId = await SignInAsync(RefreshToken);
        await SeedReferenceWithNoteAsync(microsoftId);
        var passwordId = await CreatePasswordAccountAsync();
        _tester.Forget();
        _tokens.RefreshResult = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected);

        var first = await TestConnectionAsync(microsoftId);
        var second = await TestConnectionAsync(microsoftId);
        var other = await TestConnectionAsync(passwordId);

        first.GetProperty("ok").GetBoolean().ShouldBeFalse();
        first.GetProperty("kind").GetString().ShouldBe("SignInRequired");
        second.GetProperty("kind").GetString().ShouldBe("SignInRequired");
        _tokens.RefreshedTokens.ShouldBe([RefreshToken]);
        other.GetProperty("kind").GetString().ShouldBe("Connected");
        _tester.TestedAccountIds.ShouldBe([passwordId]);
        (await AccountAsync(microsoftId)).GetProperty("needsSignIn").GetBoolean().ShouldBeTrue();

        var renewId = (await RenewAsync(microsoftId)).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RenewedRefreshToken)));
        var renewed = await CompleteAsync(renewId);

        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var completed = JsonDocument.Parse(_bodies[^1]).RootElement;
        completed.GetProperty("accountId").GetGuid().ShouldBe(microsoftId);
        completed.GetProperty("renewed").GetBoolean().ShouldBeTrue();
        completed.GetProperty("mailboxVerified").GetBoolean().ShouldBeTrue();
        var account = await AccountAsync(microsoftId);
        account.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        account.GetProperty("lastError").ValueKind.ShouldBe(JsonValueKind.Null);
        Unprotect(await StoredSecretAsync(microsoftId)).ShouldBe(RenewedRefreshToken);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(2);
        (await check.MessageRefs.CountAsync(message => message.SourceAccountId == microsoftId)).ShouldBe(1);
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        var everything = Everything();
        everything.ShouldNotContain(RefreshToken);
        everything.ShouldNotContain(RenewedRefreshToken);
        everything.ShouldNotContain(AccessToken);
        everything.ShouldNotContain(MailboxPassword);
    }

    [Test]
    public async Task A_renewal_the_mailbox_refuses_is_a_failed_dependency_and_keeps_the_stored_secret_and_the_flag()
    {
        var microsoftId = await SignInAsync(RefreshToken);
        _tokens.RefreshResult = MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Rejected);
        await TestConnectionAsync(microsoftId);
        var secretBefore = await StoredSecretAsync(microsoftId);
        var renewId = (await RenewAsync(microsoftId)).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RenewedRefreshToken)));
        _tester.Result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed);

        var refused = await CompleteAsync(renewId);
        var spent = await CompleteAsync(renewId);

        refused.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        spent.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StoredSecretAsync(microsoftId)).ShouldBe(secretBefore);
        Unprotect(secretBefore).ShouldBe(RefreshToken);
        (await AccountAsync(microsoftId)).GetProperty("needsSignIn").GetBoolean().ShouldBeTrue();
        var everything = Everything();
        everything.ShouldNotContain(AccessToken);
        everything.ShouldNotContain(RenewedRefreshToken);
    }

    [Test]
    public async Task A_new_account_the_mailbox_refuses_is_a_failed_dependency_and_nothing_is_created()
    {
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _tester.Result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed);

        var refused = await CompleteAsync(signInId);

        refused.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        (await _client.GetStringAsync(AccountsPath)).ShouldBe("[]");
        var everything = Everything();
        everything.ShouldNotContain(AccessToken);
        everything.ShouldNotContain(RefreshToken);
    }

    [TestCase(SourceConnectionTestKind.ServerUnreachable)]
    [TestCase(SourceConnectionTestKind.TlsFailed)]
    [TestCase(SourceConnectionTestKind.Failed)]
    public async Task A_mail_server_that_cannot_be_checked_does_not_throw_the_sign_in_away_and_is_reported_as_unverified(
        SourceConnectionTestKind kind)
    {
        _tester.Result = SourceConnectionTestResult.Failure(kind);
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));

        var done = await CompleteAsync(signInId);

        done.StatusCode.ShouldBe(HttpStatusCode.Created);
        var completed = JsonDocument.Parse(_bodies[^1]).RootElement;
        completed.GetProperty("mailboxVerified").GetBoolean().ShouldBeFalse();
        Unprotect(await StoredSecretAsync(completed.GetProperty("accountId").GetGuid())).ShouldBe(RefreshToken);
    }

    [Test]
    public async Task Declined_expired_and_unknown_sign_ins_answer_their_own_status_and_create_nothing()
    {
        var declinedId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Declined));
        var declined = await CompleteAsync(declinedId);
        var afterDeclined = await CompleteAsync(declinedId);

        var expiredId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(ExpiresInSeconds));
        var pollsBefore = _tokens.PolledDeviceCodes.Count;
        var expired = await CompleteAsync(expiredId);

        var unknown = await CompleteAsync(Guid.NewGuid());

        declined.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        afterDeclined.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        expired.StatusCode.ShouldBe(HttpStatusCode.Gone);
        _tokens.PolledDeviceCodes.Count.ShouldBe(pollsBefore);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetStringAsync(AccountsPath)).ShouldBe("[]");
    }

    [Test]
    public async Task A_final_failure_at_microsoft_and_a_start_microsoft_refuses_are_bad_gateway()
    {
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Failed));
        var failed = await CompleteAsync(signInId);
        _tokens.DeviceCode = null;
        var refused = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });

        failed.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await _client.GetStringAsync(AccountsPath)).ShouldBe("[]");
    }

    [Test]
    public async Task A_poll_microsoft_did_not_answer_is_still_pending_and_the_sign_in_survives()
    {
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Unavailable));
        var outage = await CompleteAsync(signInId);
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        var done = await CompleteAsync(signInId);

        outage.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await outage.Content.ReadAsStringAsync()).ShouldBeEmpty();
        done.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task Renewing_a_password_account_is_a_bad_request_and_an_unknown_account_is_not_found()
    {
        var passwordId = await CreatePasswordAccountAsync();

        var password = await PostAsync($"{StartPath}/accounts/{passwordId}");
        var unknown = await PostAsync($"{StartPath}/accounts/{Guid.NewGuid()}");

        password.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _tokens.StartCount.ShouldBe(0);
    }

    [Test]
    public async Task More_than_three_pending_sign_ins_are_refused_until_one_expires()
    {
        for (var index = 0; index < Capacity; index++)
        {
            await StartNewAsync();
        }

        var refused = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });
        _time.Advance(TimeSpan.FromSeconds(ExpiresInSeconds));
        var accepted = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(MailboxAddress)]
    [TestCase("SomeOne@Outlook.COM")]
    public async Task A_mailbox_that_already_has_a_microsoft_account_cannot_be_started_again(string address)
    {
        await SignInAsync(RefreshToken);
        var startsBefore = _tokens.StartCount;

        var response = await PostAsync(StartPath, new { displayName = "Again", mailboxAddress = address });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        _tokens.StartCount.ShouldBe(startsBefore);
    }

    [Test]
    public async Task A_mailbox_that_already_has_a_password_account_cannot_be_started()
    {
        await PostAsync(
            AccountsPath,
            new { displayName = "Private", host = MicrosoftHost, port = 993, useSsl = true, userName = MailboxAddress, password = MailboxPassword });

        var response = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        _tokens.StartCount.ShouldBe(0);
    }

    [Test]
    public async Task Two_sign_ins_started_for_the_same_new_mailbox_create_one_account_and_refuse_the_second()
    {
        var firstId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        var secondId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RotatedRefreshToken)));

        var first = await CompleteAsync(firstId);
        var second = await CompleteAsync(secondId);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.GetArrayLength().ShouldBe(1);
        var everything = Everything();
        everything.ShouldNotContain(RotatedRefreshToken);
    }

    [Test]
    public async Task Sign_ins_completed_at_the_same_moment_for_one_new_mailbox_create_exactly_one_account()
    {
        var signInIds = new List<Guid>();
        for (var index = 0; index < Capacity; index++)
        {
            signInIds.Add((await StartNewAsync()).GetProperty("signInId").GetGuid());
        }

        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        for (var index = 0; index < Capacity; index++)
        {
            _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, $"{RefreshToken}-{index}")));
        }

        var answers = await Task.WhenAll(signInIds.Select(id => Task.Run(() => _client.PostAsync($"{StartPath}/{id}/complete", content: null))));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(Capacity - 1);
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task A_password_account_and_a_sign_in_completed_at_the_same_moment_for_one_mailbox_store_it_once()
    {
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, RefreshToken)));
        var password = new
        {
            displayName = "Private", host = MicrosoftHost, port = 993, useSsl = true, userName = MailboxAddress, password = MailboxPassword,
        };

        var answers = await Task.WhenAll(
            Task.Run(() => _client.PostAsJsonAsync(AccountsPath, password)),
            Task.Run(() => _client.PostAsync($"{StartPath}/{signInId}/complete", content: null)));

        answers.Count(answer => answer.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created).ShouldBe(1);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(1);
        JsonDocument.Parse(await _client.GetStringAsync(AccountsPath)).RootElement.GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task The_account_list_shows_kind_and_sign_in_state_of_every_account_and_never_a_secret()
    {
        var microsoftId = await SignInAsync(RefreshToken);
        var passwordId = await CreatePasswordAccountAsync();

        var text = await _client.GetStringAsync(AccountsPath);
        _bodies.Add(text);

        var list = JsonDocument.Parse(text).RootElement.EnumerateArray().ToList();
        list.Count.ShouldBe(2);
        var microsoft = list.Single(account => account.GetProperty("id").GetGuid() == microsoftId);
        var password = list.Single(account => account.GetProperty("id").GetGuid() == passwordId);
        microsoft.GetProperty("authKind").GetString().ShouldBe("MicrosoftOAuth");
        microsoft.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        password.GetProperty("authKind").GetString().ShouldBe("Password");
        password.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        text.ShouldNotContain("ecret");
        text.ShouldNotContain(RefreshToken);
        text.ShouldNotContain(MailboxPassword);
        text.ShouldNotContain(await StoredSecretAsync(microsoftId));
        text.ShouldNotContain(await StoredSecretAsync(passwordId));
    }

    private async Task UseFactoryAsync(string clientId)
    {
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<IMicrosoftTokenClient>(_tokens);
            services.AddSingleton<ISourceConnectionTester>(_tester);
            services.AddSingleton<TimeProvider>(_time);
            services.Configure<MicrosoftSignInOptions>(options =>
            {
                options.ClientId = clientId;
                options.Tenant = MicrosoftSignInOptions.DefaultTenant;
            });
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object? body = null)
    {
        var response = body is null ? await _client.PostAsync(path, content: null) : await _client.PostAsJsonAsync(path, body);
        _bodies.Add(await response.Content.ReadAsStringAsync());
        if (path == StartPath || path.Contains("/accounts/", StringComparison.Ordinal))
        {
            _startBodies.Add(_bodies[^1]);
        }

        return response;
    }

    private async Task<JsonElement> StartNewAsync()
    {
        var response = await PostAsync(StartPath, new { displayName = DisplayName, mailboxAddress = MailboxAddress });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(_bodies[^1]).RootElement;
    }

    private async Task<JsonElement> RenewAsync(Guid accountId)
    {
        var response = await PostAsync($"{StartPath}/accounts/{accountId}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(_bodies[^1]).RootElement;
    }

    private Task<HttpResponseMessage> CompleteAsync(Guid signInId) => PostAsync($"{StartPath}/{signInId}/complete");

    private async Task<Guid> SignInAsync(string refreshToken)
    {
        var signInId = (await StartNewAsync()).GetProperty("signInId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(IntervalSeconds));
        _tokens.PollResults.Enqueue(MicrosoftTokenPollResult.Succeeded(new MicrosoftTokens(AccessToken, refreshToken)));
        var completed = await CompleteAsync(signInId);
        completed.StatusCode.ShouldBe(HttpStatusCode.Created);
        return JsonDocument.Parse(_bodies[^1]).RootElement.GetProperty("accountId").GetGuid();
    }

    private async Task<Guid> CreatePasswordAccountAsync()
    {
        var response = await PostAsync(
            AccountsPath,
            new { displayName = "Private", host = "imap.example.org", port = 993, useSsl = true, userName = "me", password = MailboxPassword });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonSerializer.Deserialize<Guid>(_bodies[^1]);
    }

    private async Task<JsonElement> TestConnectionAsync(Guid accountId)
    {
        var response = await PostAsync($"{AccountsPath}/{accountId}/test");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(_bodies[^1]).RootElement;
    }

    private async Task<JsonElement> AccountAsync(Guid accountId)
    {
        var text = await _client.GetStringAsync(AccountsPath);
        _bodies.Add(text);
        return JsonDocument.Parse(text).RootElement.EnumerateArray().Single(account => account.GetProperty("id").GetGuid() == accountId);
    }

    private static async Task<string> StoredSecretAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == accountId)).ProtectedSecret;
    }

    private static async Task SeedReferenceWithNoteAsync(Guid accountId)
    {
        var now = Start.UtcDateTime;
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = "7:1", Platform = MessagePlatform.Mail, SenderName = "Anna",
            SenderAddress = "anna@example.org", Subject = "s", ReceivedUtc = now, State = ProcessingState.Distilled, CreatedUtc = now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
            Language = "en", CreatedUtc = now, ExpiresUtc = now.AddDays(30),
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
    }

    private string Unprotect(string protectedSecret) =>
        _factory.Services.GetRequiredService<ISecretProtector>().Unprotect(protectedSecret);

    private string Everything() =>
        string.Join("\n", _bodies.Where(body => !_startBodies.Contains(body)).Concat(_factory.Logs.AllText));
}
