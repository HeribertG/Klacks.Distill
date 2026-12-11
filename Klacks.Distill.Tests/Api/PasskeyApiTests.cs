// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Architecture;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Passkeys through the HTTP pipeline in the internet mode (adjustable clock, software authenticator): a fresh session registers a
/// passkey, which then signs in without a user name and confirms a stale session; the answer is refused for a wrong origin, a wrong
/// RP-ID, a used, expired or missing ceremony and a signature counter that does not grow (0/0 passes); a locked password way never
/// closes the passkey way; only a passkey proof lifts the locks, never in a session restricted to the recovery way; a removal ends the
/// other sessions; the local mode has no passkey route. The recovery way (security review 2026-12-06): a session opened with a recovery
/// code adds ways in, but its protected changes are announced (202) and wait, its changes that could outlast a cancel are refused, a
/// passkey it adds opens only restricted sessions, and a sign-in with the owner's passkey or authenticator cancels everything.
/// </summary>
[TestFixture]
public class PasskeyApiTests
{
    private const string LoginPath = "/api/session/login";
    private const string StatePath = "/api/session";
    private const string SignInOptionsPath = "/api/session/passkey/options";
    private const string SignInPath = "/api/session/passkey";
    private const string StepUpOptionsPath = "/api/session/step-up/passkey/options";
    private const string StepUpPath = "/api/session/step-up/passkey";
    private const string PasskeysPath = "/api/session/passkeys";
    private const string RegistrationOptionsPath = "/api/session/passkeys/options";
    private const string LocksPath = "/api/session/locks";
    private const string DevicesPath = "/api/session/devices";
    private const string StatusPath = "/api/session/second-factor";
    private const string PendingPath = "/api/session/pending-changes";
    private const string CancelWithCodePath = "/api/session/pending-changes/cancel";
    private const string NoticePath = "/api/session/pending-changes/notice";
    private const string Password = "passkey-api-password-4f8a";
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string TestTotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string Unreadable = "not-protected-yet";
    private const string Label = "Laptop";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory? _factory;
    private readonly Dictionary<HttpClient, string> _sessionCookies = [];

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-passkey-{Guid.NewGuid():N}");
        _time = new AdjustableTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task A_registered_passkey_signs_in_without_a_user_name_and_is_listed_renamed_and_logged()
    {
        var factory = await InternetFactoryAsync();
        using var owner = await SignInWithCodeAsync(factory);
        using var passkey = new SoftwarePasskey();

        var options = await owner.PostAsync(RegistrationOptionsPath, null);
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = options.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith(PasskeyCookie.Name, StringComparison.Ordinal));
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/", Case.Insensitive);
        cookie.ShouldNotContain("domain", Case.Insensitive);
        var optionsJson = await options.Content.ReadAsStringAsync();
        var created = JsonDocument.Parse(optionsJson).RootElement;
        created.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString().ShouldBe("required");
        created.GetProperty("authenticatorSelection").GetProperty("userVerification").GetString().ShouldBe("required");
        created.GetProperty("attestation").GetString().ShouldBe("none");
        created.GetProperty("rp").GetProperty("id").GetString().ShouldBe(PublicHost);

        var registered = await owner.PostAsync(PasskeysPath, JsonContent.Create(new { label = $"  {Label}  ", credential = passkey.Register(optionsJson, PublicOrigin, PublicHost) }));
        registered.StatusCode.ShouldBe(HttpStatusCode.Created);
        var list = JsonDocument.Parse(await owner.GetStringAsync(PasskeysPath)).RootElement.EnumerateArray().ToList();
        list.Single().GetProperty("label").GetString().ShouldBe(Label);
        list.Single().ToString().ShouldNotContain("credential", Case.Insensitive);
        JsonDocument.Parse(await owner.GetStringAsync(StatusPath)).RootElement.GetProperty("passkeyCount").GetInt32().ShouldBe(1);

        using var phone = PublicClient(factory);
        JsonDocument.Parse(await phone.GetStringAsync(StatePath)).RootElement.GetProperty("passkeysEnabled").GetBoolean().ShouldBeTrue();
        (await PasskeySignInAsync(phone, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await phone.GetAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var id = list.Single().GetProperty("id").GetGuid();
        (await phone.PutAsync($"{PasskeysPath}/{id}", JsonContent.Create(new { label = "Telefon" }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await phone.PutAsync($"{PasskeysPath}/{id}", JsonContent.Create(new { label = "bad\u0007" }))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await phone.PutAsync($"{PasskeysPath}/{Guid.NewGuid()}", JsonContent.Create(new { label = "x" }))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.OwnerPasskeys.SingleAsync();
        stored.Label.ShouldBe("Telefon");
        stored.SignCount.ShouldBe(1);
        stored.LastUsedUtc.ShouldBe(_time.GetUtcNow().UtcDateTime);
        stored.Transports.ShouldBe(PasskeyTransports.Internal | PasskeyTransports.Hybrid);
        var events = await check.SignInEvents.ToListAsync();
        events.ShouldContain(row => row.Kind == SignInEventKind.PasskeyAdded && row.Outcome == SignInEventOutcome.Succeeded);
        events.ShouldContain(row => row.Kind == SignInEventKind.SignIn && row.Method == OwnerAuthMethod.Passkey && row.Outcome == SignInEventOutcome.Succeeded);
        (await check.OwnerSessions.CountAsync(session => session.AuthMethod == OwnerAuthMethod.Passkey && session.PasskeyVerifiedUtc != null)).ShouldBe(1);
        string.Join("\n", factory.Logs.AllText).ShouldNotContain(Label);
    }

    [TestCase("https://evil.example.ch", PublicHost)]
    [TestCase("https://distill.klacks-software.ch:8443", PublicHost)]
    [TestCase(PublicOrigin, "klacks-software.ch")]
    [TestCase(PublicOrigin, "evil.example.ch")]
    public async Task An_answer_for_another_origin_or_rp_id_is_refused(string origin, string rpId)
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = PublicClient(factory);

        (await PasskeySignInAsync(client, passkey, origin, rpId)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.SignIn && row.Method == OwnerAuthMethod.Passkey && row.Outcome == SignInEventOutcome.Failed))
            .ShouldBe(1);
    }

    [Test]
    public async Task A_ceremony_answers_once_and_only_within_five_minutes()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin), HandleCookies = false });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        var (ceremony, optionsJson) = await StartSignInAsync(client);
        var answer = passkey.Assert(optionsJson, PublicOrigin, PublicHost);
        (await SendWithCeremonyAsync(client, ceremony, answer)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendWithCeremonyAsync(client, ceremony, passkey.Assert(optionsJson, PublicOrigin, PublicHost))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var (late, lateOptions) = await StartSignInAsync(client);
        _time.Advance(TimeSpan.FromMinutes(PasskeyDefaults.CeremonyMinutes).Add(TimeSpan.FromSeconds(1)));
        (await SendWithCeremonyAsync(client, late, passkey.Assert(lateOptions, PublicOrigin, PublicHost))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var (_, noCookieOptions) = await StartSignInAsync(client);
        (await client.PostAsync(SignInPath, JsonContent.Create(new { credential = passkey.Assert(noCookieOptions, PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        string.Join("\n", factory.Logs.AllText).ShouldNotContain(ceremony);
    }

    [Test]
    public async Task A_signature_counter_that_does_not_grow_is_refused_but_zero_after_zero_passes()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = PublicClient(factory);

        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        passkey.SignCount = 5;
        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        passkey.SignCount = 3;
        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PasskeySignInAsync(client, passkey)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        passkey.SignCount = 6;
        (await PasskeySignInAsync(client, passkey, nextSignCount: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_locked_password_way_never_closes_the_passkey_way()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        await using (var seed = TestDatabase.CreateContext())
        {
            var until = _time.GetUtcNow().UtcDateTime.AddHours(AuthThrottleDefaults.PasswordPathMaxLockHours);
            seed.AuthThrottles.AddRange(
                new AuthThrottleEntry { Key = AuthThrottleCounters.PasswordPathKey, Failures = 10, WindowStartUtc = _time.GetUtcNow().UtcDateTime, LockedUntilUtc = until, LockLevel = 3 },
                new AuthThrottleEntry { Key = AuthThrottleCounters.AddressKey(null), Failures = 5, WindowStartUtc = _time.GetUtcNow().UtcDateTime, LockedUntilUtc = until },
                new AuthThrottleEntry { Key = AuthThrottleCounters.AddressKey(null, AuthThrottleCounters.RecoveryAddressKeyPrefix), Failures = 5, WindowStartUtc = _time.GetUtcNow().UtcDateTime, LockedUntilUtc = until },
                new AuthThrottleEntry { Key = AuthThrottleCounters.RecoveryPathKey, Failures = 10, WindowStartUtc = _time.GetUtcNow().UtcDateTime, LockedUntilUtc = until });
            await seed.SaveChangesAsync();
        }

        using var client = PublicClient(factory);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await client.PostAsync(LoginPath, JsonContent.Create(new { password = Password, totpCode = CurrentCode() }))).StatusCode
            .ShouldBe(HttpStatusCode.TooManyRequests);
        (await PasskeySignInAsync(client, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_passkey_way_has_its_own_address_counter()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = PublicClient(factory);
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await PasskeySignInAsync(client, passkey, "https://evil.example.ch")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var locked = await PasskeySignInAsync(client, passkey);
        locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        locked.Headers.RetryAfter.ShouldNotBeNull();
        await using var check = TestDatabase.CreateContext();
        (await check.AuthThrottles.Select(entry => entry.Key).ToListAsync())
            .ShouldBe([AuthThrottleCounters.AddressKey(null, AuthThrottleCounters.PasskeyAddressKeyPrefix)]);
    }

    [Test]
    public async Task A_stale_session_is_confirmed_by_passkey_and_only_a_passkey_proof_lifts_the_locks()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = await SignInWithCodeAsync(factory);

        var byCode = await client.DeleteAsync(LocksPath);
        byCode.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        byCode.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.PasskeyHeaderValue);

        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));
        var stale = await client.PostAsync(RegistrationOptionsPath, null);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.ResponseHeaderValue);

        var options = await client.PostAsync(StepUpOptionsPath, null);
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var optionsJson = await options.Content.ReadAsStringAsync();
        JsonDocument.Parse(optionsJson).RootElement.GetProperty("allowCredentials").GetArrayLength().ShouldBe(1);
        (await client.PostAsync(StepUpPath, JsonContent.Create(new { credential = passkey.Assert(optionsJson, "https://evil.example.ch", PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        options = await client.PostAsync(StepUpOptionsPath, null);
        (await client.PostAsync(StepUpPath, JsonContent.Create(new { credential = passkey.Assert(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsync(RegistrationOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var seed = TestDatabase.CreateContext())
        {
            seed.AuthThrottles.Add(new AuthThrottleEntry
            {
                Key = AuthThrottleCounters.PasswordPathKey, Failures = 10, WindowStartUtc = _time.GetUtcNow().UtcDateTime,
                LockedUntilUtc = _time.GetUtcNow().UtcDateTime.AddHours(1), LockLevel = 2,
            });
            await seed.SaveChangesAsync();
        }

        (await client.DeleteAsync(LocksPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var check = TestDatabase.CreateContext();
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.LocksLifted)).ShouldBe(1);
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.StepUp && row.Method == OwnerAuthMethod.Passkey && row.Outcome == SignInEventOutcome.Succeeded))
            .ShouldBe(1);
    }

    [Test]
    public async Task A_wrong_authenticator_code_on_the_step_up_does_not_lock_the_passkey_step_up()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = await SignInWithCodeAsync(factory);
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await client.PostAsync("/api/session/step-up", JsonContent.Create(new { password = Password, totpCode = "000000" }));
        }

        var options = await client.PostAsync(StepUpOptionsPath, null);
        (await client.PostAsync(StepUpPath, JsonContent.Create(new { credential = passkey.Assert(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Removing_a_passkey_needs_a_fresh_sign_in_and_ends_every_other_session()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var other = PublicClient(factory);
        (await PasskeySignInAsync(other, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var client = await SignInWithCodeAsync(factory);
        var id = JsonDocument.Parse(await client.GetStringAsync(PasskeysPath)).RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        (await client.DeleteAsync($"{PasskeysPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"{PasskeysPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await other.GetAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync(DevicesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsync(StepUpOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PasskeySignInAsync(PublicClient(factory), passkey)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.PasskeyRemoved)).ShouldBe(1);
    }

    [Test]
    public async Task A_ceremony_answers_only_for_its_own_purpose_and_session()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);
        using var other = await SignInWithCodeAsync(factory);
        using var bare = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin), HandleCookies = false });
        bare.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        var (stepUpCeremony, stepUpOptions) = await StartCeremonyAsync(owner, StepUpOptionsPath);
        (await SendWithCeremonyAsync(bare, stepUpCeremony, passkey.Assert(stepUpOptions, PublicOrigin, PublicHost))).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);

        var (otherCeremony, otherOptions) = await StartCeremonyAsync(other, StepUpOptionsPath);
        var request = new HttpRequestMessage(HttpMethod.Post, StepUpPath)
        {
            Content = JsonContent.Create(new { credential = passkey.Assert(otherOptions, PublicOrigin, PublicHost) }),
        };
        request.Headers.Add(HeaderNames.Cookie, $"{SessionCookie.InternetName}={SessionOf(owner)}; {PasskeyCookie.Name}={otherCeremony}");
        (await bare.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task A_session_opened_with_a_recovery_code_cannot_lift_the_locks_not_even_after_a_passkey_step_up()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        var codes = await NewRecoveryCodesAsync(factory);

        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        ShouldBeRestricted(await travel.DeleteAsync(LocksPath));

        using var own = new SoftwarePasskey();
        var options = await travel.PostAsync(RegistrationOptionsPath, null);
        (await travel.PostAsync(PasskeysPath, JsonContent.Create(new { label = "own", credential = own.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var stepUp = await travel.PostAsync(StepUpOptionsPath, null);
        own.UserHandle = passkey.UserHandle;
        (await travel.PostAsync(StepUpPath, JsonContent.Create(new { credential = own.Assert(await stepUp.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeRestricted(await travel.DeleteAsync(LocksPath));

        using var withOwn = PublicClient(factory);
        (await PasskeySignInAsync(withOwn, own)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeRestricted(await withOwn.DeleteAsync(LocksPath));
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.LocksLifted && row.Outcome == SignInEventOutcome.Succeeded)).ShouldBe(0);
    }

    [Test]
    public async Task A_recovery_session_adds_ways_in_but_its_protected_changes_wait_and_the_owners_passkey_cancels_them()
    {
        var factory = await InternetFactoryAsync();
        using var ownerKey = await RegisterAsync(factory);
        var codes = await NewRecoveryCodesAsync(factory);
        Guid ownerPasskeyId;
        await using (var before = TestDatabase.CreateContext())
        {
            ownerPasskeyId = (await before.OwnerPasskeys.SingleAsync()).Id;
        }

        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        var effectiveUtc = _time.GetUtcNow().UtcDateTime.AddHours(RecoveryRestrictionDefaults.WaitHours);
        var removal = await travel.DeleteAsync($"{PasskeysPath}/{ownerPasskeyId}");
        removal.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonDocument.Parse(await removal.Content.ReadAsStringAsync()).RootElement.GetProperty("effectiveUtc").GetDateTime()
            .ShouldBe(effectiveUtc, TimeSpan.FromSeconds(1));
        (await travel.DeleteAsync($"{PasskeysPath}/{ownerPasskeyId}")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await travel.PostAsync("/api/session/password", JsonContent.Create(new { currentPassword = Password, newPassword = "a-strangers-password-77x" })))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await travel.PostAsync("/api/session/totp/enrolment", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        foreach (var route in UnrestrictedRoutes())
        {
            ShouldBeRestricted(await SendAsync(travel, route));
        }

        using var stranger = new SoftwarePasskey();
        var options = await travel.PostAsync(RegistrationOptionsPath, null);
        (await travel.PostAsync(PasskeysPath, JsonContent.Create(new { label = "stranger", credential = stranger.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var pending = JsonDocument.Parse(await travel.GetStringAsync(PendingPath)).RootElement;
        pending.GetProperty("recoveryRestricted").GetBoolean().ShouldBeTrue();
        pending.GetProperty("changes").GetArrayLength().ShouldBe(5);

        using var withStranger = PublicClient(factory);
        (await PasskeySignInAsync(withStranger, stranger)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonDocument.Parse(await withStranger.GetStringAsync(PendingPath)).RootElement.GetProperty("recoveryRestricted").GetBoolean().ShouldBeTrue();
        (await withStranger.DeleteAsync($"{PasskeysPath}/{ownerPasskeyId}")).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using var back = PublicClient(factory);
        (await PasskeySignInAsync(back, ownerKey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = JsonDocument.Parse(await back.GetStringAsync(PendingPath)).RootElement;
        after.GetProperty("recoveryRestricted").GetBoolean().ShouldBeFalse();
        after.GetProperty("changes").GetArrayLength().ShouldBe(0);
        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await withStranger.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerPasskeys.Select(passkey => passkey.Id).ToListAsync()).ShouldBe([ownerPasskeyId]);
        (await check.SignInEvents.CountAsync(row => row.Outcome == SignInEventOutcome.Announced)).ShouldBe(4);
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.PendingChangesCancelled)).ShouldBe(1);
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.PasskeyRemoved && row.Outcome == SignInEventOutcome.Succeeded)).ShouldBe(0);
    }

    [TestCaseSource(nameof(UnrestrictedRoutes))]
    public async Task Every_route_that_needs_an_unrestricted_session_answers_403_to_a_recovery_session(WriteRoute route)
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);

        ShouldBeRestricted(await SendAsync(travel, route));
    }

    [Test]
    public async Task A_recovery_session_may_change_the_note_language_and_lower_the_budget_but_never_raise_it()
    {
        const string settingsPath = "/api/settings";
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        var budget = JsonDocument.Parse(await travel.GetStringAsync(settingsPath)).RootElement.GetProperty("dailyTokenBudget").GetInt32();

        var raise = await travel.PutAsJsonAsync(settingsPath, new { noteLanguage = "fr", dailyTokenBudget = budget + 1 });
        ShouldBeRestricted(raise);
        JsonDocument.Parse(await travel.GetStringAsync(settingsPath)).RootElement.GetProperty("noteLanguage").GetString().ShouldNotBe("fr");

        (await travel.PutAsJsonAsync(settingsPath, new { noteLanguage = "fr", dailyTokenBudget = budget })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await travel.PutAsJsonAsync(settingsPath, new { noteLanguage = "fr", dailyTokenBudget = budget - 1 })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var stored = JsonDocument.Parse(await travel.GetStringAsync(settingsPath)).RootElement;
        stored.GetProperty("noteLanguage").GetString().ShouldBe("fr");
        stored.GetProperty("dailyTokenBudget").GetInt32().ShouldBe(budget - 1);

        using var owner = await SignInWithCodeAsync(factory);
        (await owner.PutAsJsonAsync(settingsPath, new { noteLanguage = "fr", dailyTokenBudget = budget + 1 })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_recovery_session_confirming_a_higher_daily_token_limit_is_refused_and_the_owner_may()
    {
        const string settingsPath = "/api/settings";
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        var budget = JsonDocument.Parse(await travel.GetStringAsync(settingsPath)).RootElement.GetProperty("dailyTokenBudget").GetInt32();
        var store = factory.Services.GetRequiredService<IPendingAssistantActionStore>();
        Guid OpenRaise()
        {
            var action = new PendingAssistantAction(
                Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], (budget + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), null,
                _time.GetUtcNow().UtcDateTime.AddMinutes(5));
            store.Open(action);
            return action.Id;
        }

        var refused = await travel.PostAsync($"/api/assistant/actions/{OpenRaise()}/confirm", null);
        refused.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("outcome").GetString()
            .ShouldBe(nameof(AssistantActionOutcome.Refused));
        JsonDocument.Parse(await travel.GetStringAsync(settingsPath)).RootElement.GetProperty("dailyTokenBudget").GetInt32().ShouldBe(budget);

        using var owner = await SignInWithCodeAsync(factory);
        var executed = await owner.PostAsync($"/api/assistant/actions/{OpenRaise()}/confirm", null);
        JsonDocument.Parse(await executed.Content.ReadAsStringAsync()).RootElement.GetProperty("outcome").GetString()
            .ShouldBe(nameof(AssistantActionOutcome.Executed));
        JsonDocument.Parse(await owner.GetStringAsync(settingsPath)).RootElement.GetProperty("dailyTokenBudget").GetInt32().ShouldBe(budget + 1);
    }

    [Test]
    public async Task A_passkey_in_its_wait_never_confirms_an_unrestricted_session_and_a_restricted_one_cannot_end_other_sessions()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        using var stranger = new SoftwarePasskey();
        var options = await travel.PostAsync(RegistrationOptionsPath, null);
        (await travel.PostAsync(PasskeysPath, JsonContent.Create(new { label = "stranger", credential = stranger.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        ShouldBeRestricted(await travel.DeleteAsync(DevicesPath));
        ShouldBeRestricted(await travel.DeleteAsync($"{DevicesPath}/{Guid.NewGuid()}"));
        var stepUp = await owner.PostAsync(StepUpOptionsPath, null);
        (await owner.PostAsync(StepUpPath, JsonContent.Create(new { credential = stranger.Assert(await stepUp.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.StepUp && row.Outcome == SignInEventOutcome.Failed)).ShouldBe(1);
    }

    [Test]
    public async Task A_passkey_whose_wait_ended_signs_in_unrestricted_without_a_cancel_in_the_log()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var stranger = new SoftwarePasskey();
        using (var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]))
        {
            var options = await travel.PostAsync(RegistrationOptionsPath, null);
            (await travel.PostAsync(PasskeysPath, JsonContent.Create(new { label = "later", credential = stranger.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
                .StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours));
        using var later = PublicClient(factory);
        (await PasskeySignInAsync(later, stranger)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var pending = JsonDocument.Parse(await later.GetStringAsync(PendingPath)).RootElement;
        pending.GetProperty("recoveryRestricted").GetBoolean().ShouldBeFalse();
        pending.GetProperty("changes").GetArrayLength().ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.PendingChangesCancelled)).ShouldBe(0);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task After_the_wait_a_new_recovery_sign_in_does_the_announced_change_once()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using (var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]))
        {
            (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours) - TimeSpan.FromMinutes(1));
        using (var early = await SignInWithRecoveryCodeAsync(factory, codes[1]))
        {
            (await early.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        using var later = await SignInWithRecoveryCodeAsync(factory, codes[2]);
        var renewed = await later.PostAsync("/api/session/recovery-codes", null);
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await renewed.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes").GetArrayLength()
            .ShouldBe(RecoveryCodeDefaults.Count);
        (await later.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task The_owner_cancels_on_request_and_a_sign_in_with_the_authenticator_cancels_too()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);

        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        ShouldBeRestricted(await travel.DeleteAsync(PendingPath));
        (await owner.DeleteAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("changes").GetArrayLength().ShouldBe(0);

        using var again = await SignInWithRecoveryCodeAsync(factory, codes[1]);
        (await again.PostAsync("/api/session/password", JsonContent.Create(new { currentPassword = Password, newPassword = "a-strangers-password-77x" })))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var owner2 = await SignInWithCodeAsync(factory);
        (await again.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        JsonDocument.Parse(await owner2.GetStringAsync(PendingPath)).RootElement.GetProperty("changes").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task An_open_owner_session_sees_a_later_announcement_with_its_times_and_cancels_it_only_after_a_fresh_confirmation()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));

        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var listed = JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement;
        listed.GetProperty("recoveryRestricted").GetBoolean().ShouldBeFalse();
        var change = listed.GetProperty("changes").EnumerateArray().Single();
        change.GetProperty("kind").GetString().ShouldBe(nameof(SignInEventKind.RecoveryCodesRenewed));
        var requested = change.GetProperty("requestedUtc").GetDateTime();
        change.GetProperty("effectiveUtc").GetDateTime().ShouldBe(requested.AddHours(RecoveryRestrictionDefaults.WaitHours));

        var stale = await owner.DeleteAsync(PendingPath);
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.ResponseHeaderValue);
        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await owner.PostAsync("/api/session/step-up", JsonContent.Create(new { password = Password, totpCode = CurrentCode() })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await owner.DeleteAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("changes").GetArrayLength().ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
        var cancel = await check.SignInEvents.SingleAsync(row => row.Kind == SignInEventKind.PendingChangesCancelled);
        cancel.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        cancel.Method.ShouldBe(OwnerAuthMethod.PasswordTotp);
        cancel.SessionId.ShouldNotBeNull();
        SecurityAlertTriggers.IsAlert(cancel.Kind, cancel.Outcome).ShouldBeTrue();
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").GetArrayLength().ShouldBe(0);
        (await check.SignInCancelNotices.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_that_cancels_shows_only_its_own_session_what_it_cancelled_until_the_owner_confirms_it()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var earlier = await SignInWithCodeAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var announced = JsonDocument.Parse(await earlier.GetStringAsync(PendingPath)).RootElement
            .GetProperty("changes").EnumerateArray().Single().GetProperty("requestedUtc").GetDateTime();
        _time.Advance(TimeSpan.FromHours(1));

        using var owner = await SignInWithCodeAsync(factory);

        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var notices = JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").EnumerateArray().ToList();
        notices.Select(notice => notice.GetProperty("kind").GetString())
            .OrderBy(kind => kind, StringComparer.Ordinal)
            .ShouldBe(new[] { nameof(SignInEventKind.RecoveryCodesRenewed), nameof(SignInEventKind.SignIn) }.Order(StringComparer.Ordinal));
        var renewed = notices.Single(notice => notice.GetProperty("kind").GetString() == nameof(SignInEventKind.RecoveryCodesRenewed));
        renewed.GetProperty("requestedUtc").GetDateTime().ShouldBe(announced);
        renewed.GetProperty("effectiveUtc").GetDateTime().ShouldBe(announced.AddHours(RecoveryRestrictionDefaults.WaitHours));
        notices.Single(notice => notice.GetProperty("kind").GetString() == nameof(SignInEventKind.SignIn))
            .GetProperty("effectiveUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").GetArrayLength().ShouldBe(2);
        JsonDocument.Parse(await earlier.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").GetArrayLength().ShouldBe(0);

        await using (var check = TestDatabase.CreateContext())
        {
            var cancel = await check.SignInEvents.SingleAsync(row => row.Kind == SignInEventKind.PendingChangesCancelled);
            cancel.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
            SecurityAlertTriggers.IsAlert(cancel.Kind, cancel.Outcome).ShouldBeTrue();
            SecurityAlertTriggers.IsRecoveryWay(cancel.Kind, cancel.Outcome, cancel.Method).ShouldBeTrue();
        }

        (await earlier.DeleteAsync(NoticePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").GetArrayLength().ShouldBe(2);
        (await owner.DeleteAsync(NoticePath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("cancelledAtSignIn").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Without_a_session_a_current_app_code_cancels_the_recovery_way_once_and_wrong_codes_lock_only_the_address()
    {
        var factory = await InternetFactoryAsync();
        var codes = await NewRecoveryCodesAsync(factory);
        using var travel = await SignInWithRecoveryCodeAsync(factory, codes[0]);
        (await travel.PostAsync("/api/session/recovery-codes", null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var anonymous = PublicClient(factory);

        (await anonymous.PostAsync(CancelWithCodePath, JsonContent.Create(new { code = string.Empty }))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await anonymous.PostAsync(CancelWithCodePath, JsonContent.Create(new { code = WrongCode() }))).StatusCode
                .ShouldBe(HttpStatusCode.UnprocessableEntity);
        }

        (await anonymous.PostAsync(CancelWithCodePath, JsonContent.Create(new { code = CurrentCode() }))).StatusCode
            .ShouldBe(HttpStatusCode.TooManyRequests);
        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        var code = CurrentCode();
        (await anonymous.PostAsync(CancelWithCodePath, JsonContent.Create(new { code }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await anonymous.PostAsync(CancelWithCodePath, JsonContent.Create(new { code }))).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await travel.GetAsync(PendingPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var check = TestDatabase.CreateContext();
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
        var cancels = await check.SignInEvents.Where(row => row.Kind == SignInEventKind.PendingChangesCancelled).ToListAsync();
        cancels.Count(row => row.Outcome == SignInEventOutcome.Succeeded).ShouldBe(1);
        cancels.Single(row => row.Outcome == SignInEventOutcome.Succeeded).SessionId.ShouldBeNull();
        cancels.Count(row => row.Outcome == SignInEventOutcome.Failed).ShouldBe(AuthThrottleDefaults.AddressMaxFailures + 1);
        (await check.SignInEvents.CountAsync(row => row.Kind == SignInEventKind.AddressLocked)).ShouldBe(1);
        (await check.AuthThrottles.SingleAsync(row => row.Key.StartsWith(AuthThrottleCounters.CancelAddressKeyPrefix))).Failures.ShouldBe(1);
    }

    [Test]
    public async Task An_answer_without_a_user_handle_passes_the_step_up_but_not_the_sign_in()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = await SignInWithCodeAsync(factory);
        passkey.UserHandle = null;

        var options = await client.PostAsync(StepUpOptionsPath, null);
        (await client.PostAsync(StepUpPath, JsonContent.Create(new { credential = passkey.Assert(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PasskeySignInAsync(PublicClient(factory), passkey)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_authenticator_without_user_verification_neither_registers_nor_signs_in()
    {
        var factory = await InternetFactoryAsync();
        using var registered = await RegisterAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);
        using var presentOnly = new SoftwarePasskey { VerifiesUser = false };

        var options = await owner.PostAsync(RegistrationOptionsPath, null);
        (await owner.PostAsync(PasskeysPath, JsonContent.Create(new { label = "x", credential = presentOnly.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        registered.VerifiesUser = false;
        (await PasskeySignInAsync(PublicClient(factory), registered)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_known_passkey_is_not_registered_twice_and_twenty_is_the_limit()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var owner = await SignInWithCodeAsync(factory);

        var again = await owner.PostAsync(RegistrationOptionsPath, null);
        (await owner.PostAsync(PasskeysPath, JsonContent.Create(new { label = "again", credential = passkey.Register(await again.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var last = new SoftwarePasskey();
        var waiting = await owner.PostAsync(RegistrationOptionsPath, null);
        await using (var seed = TestDatabase.CreateContext())
        {
            var ownerId = (await seed.OwnerPasskeys.SingleAsync()).OwnerId;
            seed.OwnerPasskeys.AddRange(Enumerable.Range(0, PasskeyDefaults.MaxPasskeys - 1).Select(index => new OwnerPasskey
            {
                Id = Guid.NewGuid(), OwnerId = ownerId, CredentialId = [(byte)index, 1, 2], PublicKey = [1], Label = $"seed {index}",
                CreatedUtc = _time.GetUtcNow().UtcDateTime,
            }));
            await seed.SaveChangesAsync();
        }

        (await owner.PostAsync(PasskeysPath, JsonContent.Create(new { label = "21st", credential = last.Register(await waiting.Content.ReadAsStringAsync(), PublicOrigin, PublicHost) })))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await owner.PostAsync(RegistrationOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(PasskeyDefaults.MaxPasskeys);
    }

    [Test]
    public async Task Removing_a_passkey_takes_the_passkey_proof_of_the_kept_session()
    {
        var factory = await InternetFactoryAsync();
        using var passkey = await RegisterAsync(factory);
        using var client = PublicClient(factory);
        (await PasskeySignInAsync(client, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var id = JsonDocument.Parse(await client.GetStringAsync(PasskeysPath)).RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        (await client.DeleteAsync($"{PasskeysPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var refused = await client.DeleteAsync(LocksPath);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(FreshSignInRequirement.ResponseHeaderName).Single().ShouldBe(FreshSignInRequirement.PasskeyHeaderValue);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc == null && session.PasskeyVerifiedUtc != null)).ShouldBe(0);
    }

    [Test]
    public async Task The_local_mode_has_no_passkey_route()
    {
        using var factory = new DistillApiFactory();
        using var client = await factory.CreateSignedInClientAsync();

        JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement.GetProperty("passkeysEnabled").GetBoolean().ShouldBeFalse();
        (await client.PostAsync(SignInOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsync(SignInPath, JsonContent.Create(new { credential = new JsonObject() }))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync(PasskeysPath)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsync(RegistrationOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsync(StepUpOptionsPath, null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<DistillApiFactory> InternetFactoryAsync()
    {
        using (var local = new DistillApiFactory())
        using (var setup = local.CreateGuardedClient())
        {
            (await setup.PostAsync("/api/session/setup", JsonContent.Create(new { password = Password }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await TestDatabase.ResetAsync();
        await SetAuthenticatorAsync(Unreadable);
        _factory = new DistillApiFactory(
            services => services.AddSingleton<TimeProvider>(_time),
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        await SetAuthenticatorAsync(_factory.Services.GetRequiredService<ISecretProtector>().Protect(TestTotpSecret));
        return _factory;
    }

    private static async Task SetAuthenticatorAsync(string protectedSecret)
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
            .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow)
            .SetProperty(owner => owner.TotpLastStep, (long?)null));
    }

    private async Task<HttpClient> SignInWithCodeAsync(DistillApiFactory factory)
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var client = PublicClient(factory);
        var signedIn = await client.PostAsync(LoginPath, JsonContent.Create(new { password = Password, totpCode = CurrentCode() }));
        signedIn.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cookie = signedIn.Headers.GetValues(HeaderNames.SetCookie).Last(value => value.StartsWith(SessionCookie.InternetName, StringComparison.Ordinal));
        _sessionCookies[client] = SetCookieHeaderValue.Parse(cookie).Value.ToString();
        return client;
    }

    private async Task<SoftwarePasskey> RegisterAsync(DistillApiFactory factory)
    {
        using var owner = await SignInWithCodeAsync(factory);
        var passkey = new SoftwarePasskey();
        var options = await owner.PostAsync(RegistrationOptionsPath, null);
        var credential = passkey.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost);
        (await owner.PostAsync(PasskeysPath, JsonContent.Create(new { label = Label, credential }))).StatusCode.ShouldBe(HttpStatusCode.Created);
        return passkey;
    }

    private async Task<IReadOnlyList<string>> NewRecoveryCodesAsync(DistillApiFactory factory)
    {
        using var owner = await SignInWithCodeAsync(factory);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var renewed = await owner.PostAsync("/api/session/recovery-codes", JsonContent.Create(new { currentCode = CurrentCode() }));
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        return [.. JsonDocument.Parse(await renewed.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes").EnumerateArray()
            .Select(code => code.GetString()!)];
    }

    private static async Task<HttpClient> SignInWithRecoveryCodeAsync(DistillApiFactory factory, string code)
    {
        var client = PublicClient(factory);
        (await client.PostAsync(LoginPath, JsonContent.Create(new { password = Password, recoveryCode = code }))).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        return client;
    }

    private static IEnumerable<WriteRoute> UnrestrictedRoutes() => WriteRouteScan.Routes.Where(route => route.Unrestricted);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, WriteRoute route) =>
        client.SendAsync(new HttpRequestMessage(new HttpMethod(route.Method), WriteRouteScan.PathOf(route)) { Content = JsonContent.Create(new { }) });

    private static void ShouldBeRestricted(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, response.RequestMessage?.RequestUri?.AbsolutePath);
        response.Headers.GetValues(UnrestrictedSessionRequirement.ResponseHeaderName).Single().ShouldBe(UnrestrictedSessionRequirement.ResponseHeaderValue);
        response.Headers.Contains(FreshSignInRequirement.ResponseHeaderName).ShouldBeFalse();
    }

    private string CurrentCode()
    {
        Base32.TryDecode(TestTotpSecret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }

    private string WrongCode()
    {
        var right = int.Parse(CurrentCode(), System.Globalization.CultureInfo.InvariantCulture);
        return ((right + 1) % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static HttpClient PublicClient(DistillApiFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }

    private static async Task<HttpResponseMessage> PasskeySignInAsync(
        HttpClient client, SoftwarePasskey passkey, string origin = PublicOrigin, string rpId = PublicHost, bool nextSignCount = true)
    {
        var options = await client.PostAsync(SignInOptionsPath, null);
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var credential = passkey.Assert(await options.Content.ReadAsStringAsync(), origin, rpId, nextSignCount);
        return await client.PostAsync(SignInPath, JsonContent.Create(new { credential }));
    }

    private static async Task<(string Ceremony, string OptionsJson)> StartSignInAsync(HttpClient client)
    {
        var options = await client.PostAsync(SignInOptionsPath, null);
        var header = options.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith(PasskeyCookie.Name, StringComparison.Ordinal));
        return (SetCookieHeaderValue.Parse(header).Value.ToString(), await options.Content.ReadAsStringAsync());
    }

    private static async Task<(string Ceremony, string OptionsJson)> StartCeremonyAsync(HttpClient client, string path)
    {
        var options = await client.PostAsync(path, null);
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var header = options.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith(PasskeyCookie.Name, StringComparison.Ordinal));
        return (SetCookieHeaderValue.Parse(header).Value.ToString(), await options.Content.ReadAsStringAsync());
    }

    private string SessionOf(HttpClient client) => _sessionCookies[client];

    private static Task<HttpResponseMessage> SendWithCeremonyAsync(HttpClient client, string ceremony, JsonObject credential)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, SignInPath) { Content = JsonContent.Create(new { credential }) };
        request.Headers.Add(HeaderNames.Cookie, $"{PasskeyCookie.Name}={ceremony}");
        return client.SendAsync(request);
    }
}
