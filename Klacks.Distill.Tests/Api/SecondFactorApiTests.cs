// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The second factor through the HTTP pipeline (local mode, adjustable clock): the set-up answers the key once and connects only with a
/// code, then the sign-in needs password and code in one request (400 without a code, the same 401 for a replayed code), a recovery code
/// signs in once, a stale session gets 403 with the fresh sign-in mark on every protected route and a 204 step-up makes the same request
/// pass with the same session and without a new cookie, a wrong step-up is 422 (never 401) and locks after five, and the key and the
/// codes never reach the log.
/// </summary>
[TestFixture]
public partial class SecondFactorApiTests
{
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string StepUpPath = "/api/session/step-up";
    private const string StatusPath = "/api/session/second-factor";
    private const string EnrolmentPath = "/api/session/totp/enrolment";
    private const string ConfirmPath = "/api/session/totp";
    private const string RecoveryCodesPath = "/api/session/recovery-codes";
    private const string DevicesPath = "/api/session/devices";
    private const string Password = "second-factor-api-password-5b2e";
    private const string WrongPassword = "second-factor-api-wrong-pass-7c1d";
    private const string SetCookieHeader = "Set-Cookie";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private AdjustableTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _time = new AdjustableTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task The_authenticator_is_set_up_with_a_code_and_then_signs_in_with_password_and_code_or_a_recovery_code_once()
    {
        using var factory = NewFactory();
        using var owner = factory.CreateGuardedClient();
        (await PostAsync(owner, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var secret = await StartEnrolmentAsync(owner);
        (await PostAsync(owner, ConfirmPath, new { code = "000000" == CodeAt(secret) ? "000001" : "000000" })).StatusCode
            .ShouldBe(HttpStatusCode.UnprocessableEntity);
        var codes = await ConfirmAsync(owner, secret);

        codes.Count.ShouldBe(RecoveryCodeDefaults.Count);
        var status = JsonDocument.Parse(await owner.GetStringAsync(StatusPath)).RootElement;
        status.GetProperty("totpEnabled").GetBoolean().ShouldBeTrue();
        status.GetProperty("recoveryCodesLeft").GetInt32().ShouldBe(RecoveryCodeDefaults.Count);
        status.ToString().ShouldNotContain(secret);

        using var device = factory.CreateGuardedClient();
        (await PostAsync(device, LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PostAsync(device, LoginPath, new { password = Password, totpCode = CodeAt(secret) })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await PostAsync(device, LoginPath, new { password = WrongPassword, totpCode = CodeAt(secret) })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(device, LoginPath, new { password = Password, totpCode = CodeAt(secret) })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        using var travel = factory.CreateGuardedClient();
        (await PostAsync(travel, LoginPath, new { password = Password, recoveryCode = codes[0].ToLowerInvariant() })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        using var again = factory.CreateGuardedClient();
        (await PostAsync(again, LoginPath, new { password = Password, recoveryCode = codes[0] })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(again, LoginPath, new { password = Password, totpCode = "123456", recoveryCode = codes[1] })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);

        var travelStatus = JsonDocument.Parse(await travel.GetStringAsync(StatusPath)).RootElement;
        travelStatus.GetProperty("replaceNeedsCurrentCode").GetBoolean().ShouldBeFalse();
        (await travel.PostAsync(EnrolmentPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var deviceStatus = JsonDocument.Parse(await device.GetStringAsync(StatusPath)).RootElement;
        deviceStatus.GetProperty("replaceNeedsCurrentCode").GetBoolean().ShouldBeTrue();
        var enrolmentWithoutCode = await device.PostAsync(EnrolmentPath, null);
        enrolmentWithoutCode.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await enrolmentWithoutCode.Content.ReadAsStringAsync()).ShouldContain("CurrentCode");
        var renewWithoutCode = await device.PostAsync(RecoveryCodesPath, null);
        renewWithoutCode.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await renewWithoutCode.Content.ReadAsStringAsync()).ShouldContain("CurrentCode");
        (await travel.PostAsync(RecoveryCodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await PostAsync(device, EnrolmentPath, new { currentCode = CodeAt(secret) })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostAsync(device, EnrolmentPath, new { currentCode = CodeAt(secret) })).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var logs = string.Join("\n", factory.Logs.AllText);
        logs.ShouldNotContain(secret);
        foreach (var code in codes)
        {
            logs.ShouldNotContain(code);
            logs.ShouldNotContain(code.Replace("-", string.Empty, StringComparison.Ordinal));
        }
    }

    [TestCase("POST", "/api/session/password")]
    [TestCase("POST", "/api/session/totp/enrolment")]
    [TestCase("POST", "/api/session/totp")]
    [TestCase("POST", "/api/session/totp/disable")]
    [TestCase("POST", "/api/session/recovery-codes")]
    [TestCase("POST", "/api/mcp/tokens")]
    [TestCase("PUT", "/api/mcp/settings")]
    [TestCase("PUT", "/api/owner-notifications/settings")]
    [TestCase("POST", "/api/owner-notifications/pairing")]
    [TestCase("POST", "/api/owner-notifications/pairing/check")]
    [TestCase("POST", "/api/owner-notifications/pairing/confirm")]
    [TestCase("DELETE", "/api/owner-notifications/pairing")]
    [TestCase("DELETE", "/api/owner-notifications/recipient")]
    [TestCase("DELETE", "/api/session/devices")]
    [TestCase("DELETE", "/api/session/devices/00000000-0000-0000-0000-000000000001")]
    [TestCase("POST", "/api/llm/providers")]
    [TestCase("PUT", "/api/llm/providers/deepseek")]
    [TestCase("PUT", "/api/microsoft-sign-in/settings")]
    [TestCase("DELETE", "/api/microsoft-sign-in/settings")]
    [TestCase("POST", "/api/private-destinations")]
    [TestCase("POST", "/api/private-destinations/resolve")]
    [TestCase("PUT", "/api/private-destinations/00000000-0000-0000-0000-000000000001")]
    [TestCase("DELETE", "/api/private-destinations/00000000-0000-0000-0000-000000000001")]
    public async Task A_stale_session_gets_403_with_the_fresh_sign_in_mark_on_every_protected_route(string method, string path)
    {
        using var factory = NewFactory();
        using var owner = factory.CreateGuardedClient();
        (await PostAsync(owner, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));

        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { }) };
        var response = await owner.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).ShouldBe([FreshSignInRequirement.ResponseHeaderValue]);
    }

    [Test]
    public async Task The_step_up_renews_the_freshness_of_the_same_session_without_a_new_cookie()
    {
        using var factory = NewFactory();
        using var owner = factory.CreateGuardedClient();
        (await PostAsync(owner, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var before = await CurrentDeviceIdAsync(owner);
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));
        var stale = await PostAsync(owner, EnrolmentPath, null);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var stepUp = await PostAsync(owner, StepUpPath, new { password = Password });

        stepUp.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        stepUp.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        (await CurrentDeviceIdAsync(owner)).ShouldBe(before);
        (await PostAsync(owner, EnrolmentPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostAsync(owner, RecoveryCodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_wrong_step_up_is_422_never_401_and_locks_this_session_after_five()
    {
        using var factory = NewFactory();
        using var owner = factory.CreateGuardedClient();
        (await PostAsync(owner, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var secret = await StartEnrolmentAsync(owner);
        await ConfirmAsync(owner, secret);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

        (await PostAsync(owner, StepUpPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            (await PostAsync(owner, StepUpPath, new { password = WrongPassword, totpCode = CodeAt(secret) })).StatusCode
                .ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        var locked = await PostAsync(owner, StepUpPath, new { password = Password, totpCode = CodeAt(secret) });
        locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        locked.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes));
        (await owner.GetAsync(StatusPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task While_the_recovery_way_is_locked_a_right_and_a_wrong_password_get_the_same_response()
    {
        using var factory = NewFactory();
        using var owner = factory.CreateGuardedClient();
        (await PostAsync(owner, SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var codes = await ConfirmAsync(owner, await StartEnrolmentAsync(owner));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var throttle = scope.ServiceProvider.GetRequiredService<IAuthThrottleRepository>();
            for (var attempt = 0; attempt < AuthThrottleDefaults.RecoveryPathMaxFailures; attempt++)
            {
                await throttle.ReserveAsync([AuthThrottleCounters.RecoveryPath], _time.GetUtcNow().UtcDateTime, CancellationToken.None);
            }
        }

        using var stranger = factory.CreateGuardedClient();
        var right = await PostAsync(stranger, LoginPath, new { password = Password, recoveryCode = codes[0] });
        var wrong = await PostAsync(stranger, LoginPath, new { password = WrongPassword, recoveryCode = codes[0] });

        right.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrong.StatusCode.ShouldBe(right.StatusCode);
        right.Headers.RetryAfter.ShouldBeNull();
        wrong.Headers.RetryAfter.ShouldBeNull();
        WithoutTrace(await wrong.Content.ReadAsStringAsync()).ShouldBe(WithoutTrace(await right.Content.ReadAsStringAsync()));
        (await PostAsync(stranger, LoginPath, new { password = Password, recoveryCode = codes[1] })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static string WithoutTrace(string body) => TraceIdPattern().Replace(body, string.Empty);

    [GeneratedRegex("\"traceId\":\"[^\"]*\"")]
    private static partial Regex TraceIdPattern();

    private DistillApiFactory NewFactory() => new(services => services.AddSingleton<TimeProvider>(_time));

    private string CodeAt(string base32Secret)
    {
        Base32.TryDecode(base32Secret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }

    private static async Task<string> StartEnrolmentAsync(HttpClient client)
    {
        var response = await PostAsync(client, EnrolmentPath, null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var secret = body.GetProperty("secret").GetString()!;
        body.GetProperty("otpAuthUri").GetString()!.ShouldContain("secret=" + secret);
        return secret;
    }

    private async Task<List<string>> ConfirmAsync(HttpClient client, string secret)
    {
        var response = await PostAsync(client, ConfirmPath, new { code = CodeAt(secret) });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes")
            .EnumerateArray().Select(code => code.GetString()!).ToList();
    }

    private static async Task<string> CurrentDeviceIdAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync(DevicesPath)).RootElement.EnumerateArray()
            .Single(device => device.GetProperty("current").GetBoolean()).GetProperty("id").GetString()!;

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object? body) =>
        client.PostAsync(path, body is null ? null : JsonContent.Create(body));
}
