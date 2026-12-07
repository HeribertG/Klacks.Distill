// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The first setup of the internet mode with a passkey instead of the authenticator app (owner decision 2026-12-07): the passkey step
/// needs the setup code, its ceremony is answered only by the browser of the latest start and only once, an expired or refused one is
/// started again, and owner, passkey and recovery codes are stored together. Afterwards the owner without an app survives a restart,
/// signs in with the passkey or with password and recovery code, renews the recovery codes, cannot remove the last passkey, and a
/// recovery session can only announce the app, which the owner's passkey sign-in cancels.
/// </summary>
[TestFixture]
public class SetupWithPasskeyApiTests
{
    private const string SetupPath = "/api/session/setup";
    private const string SetupPasskeyOptionsPath = "/api/session/setup/passkey/options";
    private const string SetupAuthenticatorPath = "/api/session/setup/authenticator";
    private const string StatePath = "/api/session";
    private const string LoginPath = "/api/session/login";
    private const string SignInOptionsPath = "/api/session/passkey/options";
    private const string SignInPath = "/api/session/passkey";
    private const string PasskeysPath = "/api/session/passkeys";
    private const string RegistrationOptionsPath = "/api/session/passkeys/options";
    private const string StatusPath = "/api/session/second-factor";
    private const string RecoveryCodesPath = "/api/session/recovery-codes";
    private const string TotpEnrolmentPath = "/api/session/totp/enrolment";
    private const string PendingPath = "/api/session/pending-changes";
    private const string CancelWithCodePath = "/api/session/pending-changes/cancel";
    private const string Password = "setup-passkey-password-7c1d";
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string Label = "Laptop";
    private const string WrongSetupCode = "AAAA-AAAA-AAAA-AAAA";
    private const string AnyTotpCode = "123456";

    private static readonly DateTimeOffset Start = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-setup-passkey-{Guid.NewGuid():N}");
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
    public async Task A_passkey_instead_of_the_app_sets_up_owner_passkey_and_recovery_codes_in_one_step()
    {
        using var browser = PublicClient(StartInternet());
        using var passkey = new SoftwarePasskey();

        var options = await browser.PostAsJsonAsync(SetupPasskeyOptionsPath, new { setupCode = SetupCode() });
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = options.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith(PasskeyCookie.Name, StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        var optionsJson = await options.Content.ReadAsStringAsync();
        JsonDocument.Parse(optionsJson).RootElement.GetProperty("authenticatorSelection").GetProperty("userVerification").GetString().ShouldBe("required");

        var setup = await SetupWithPasskeyAsync(browser, passkey.Register(optionsJson, PublicOrigin, PublicHost));

        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await setup.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes").GetArrayLength()
            .ShouldBe(RecoveryCodeDefaults.Count);
        JsonDocument.Parse(await browser.GetStringAsync(StatePath)).RootElement.GetProperty("state").GetString().ShouldBe("SignedIn");
        await using var check = TestDatabase.CreateContext();
        var owner = await check.OwnerAccounts.SingleAsync();
        owner.HasTotp.ShouldBeFalse();
        var stored = await check.OwnerPasskeys.SingleAsync();
        stored.Label.ShouldBe(Label);
        stored.UntrustedUntilUtc.ShouldBeNull();
        (await check.OwnerRecoveryCodes.CountAsync()).ShouldBe(RecoveryCodeDefaults.Count);
        var session = await check.OwnerSessions.SingleAsync();
        session.AuthMethod.ShouldBe(OwnerAuthMethod.Passkey);
        session.RecoveryRestricted.ShouldBeFalse();
        (await check.SignInEvents.SingleAsync(row => row.Kind == SignInEventKind.Setup)).Method.ShouldBe(OwnerAuthMethod.Passkey);
        string.Join("\n", _factory!.Logs.AllText).ShouldNotContain(Label);
    }

    [Test]
    public async Task The_passkey_step_needs_the_setup_code_and_sets_no_cookie_without_it()
    {
        using var browser = PublicClient(StartInternet());

        var refused = await browser.PostAsJsonAsync(SetupPasskeyOptionsPath, new { setupCode = WrongSetupCode });

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.SingleAsync()).Outcome.ShouldBe(SignInEventOutcome.Failed);
    }

    [Test]
    public async Task Another_browser_without_the_ceremony_cookie_cannot_finish_and_the_first_one_still_can()
    {
        var factory = StartInternet();
        using var owner = PublicClient(factory);
        using var stranger = PublicClient(factory);
        using var passkey = new SoftwarePasskey();
        var optionsJson = await StartAsync(owner);
        var credential = passkey.Register(optionsJson, PublicOrigin, PublicHost);

        (await SetupWithPasskeyAsync(stranger, credential)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
        }

        (await SetupWithPasskeyAsync(owner, credential)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_new_start_replaces_the_waiting_ceremony()
    {
        var factory = StartInternet();
        using var first = PublicClient(factory);
        using var second = PublicClient(factory);
        using var passkey = new SoftwarePasskey();
        var firstOptions = await StartAsync(first);
        await StartAsync(second);

        (await SetupWithPasskeyAsync(first, passkey.Register(firstOptions, PublicOrigin, PublicHost))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task An_expired_ceremony_is_409_and_a_new_start_finishes_the_setup()
    {
        using var browser = PublicClient(StartInternet());
        using var passkey = new SoftwarePasskey();
        var stale = await StartAsync(browser);
        _time.Advance(TimeSpan.FromMinutes(PasskeyDefaults.CeremonyMinutes));

        (await SetupWithPasskeyAsync(browser, passkey.Register(stale, PublicOrigin, PublicHost))).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var fresh = await StartAsync(browser);
        (await SetupWithPasskeyAsync(browser, passkey.Register(fresh, PublicOrigin, PublicHost))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_refused_answer_is_422_and_uses_the_ceremony_up()
    {
        var factory = StartInternet();
        using var browser = PublicClient(factory);
        using var replay = PublicClient(factory);
        using var passkey = new SoftwarePasskey();
        var options = await browser.PostAsJsonAsync(SetupPasskeyOptionsPath, new { setupCode = SetupCode() });
        var ceremony = SetCookieHeaderValue.Parse(
            options.Headers.GetValues(HeaderNames.SetCookie).Single(value => value.StartsWith(PasskeyCookie.Name, StringComparison.Ordinal))).Value.ToString();
        var optionsJson = await options.Content.ReadAsStringAsync();

        (await SetupWithPasskeyAsync(browser, passkey.Register(optionsJson, "https://evil.example.ch", PublicHost))).StatusCode
            .ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var again = new HttpRequestMessage(HttpMethod.Post, SetupPath)
        {
            Content = JsonContent.Create(new
            {
                password = Password, setupCode = SetupCode(), passkeyLabel = Label, passkeyCredential = passkey.Register(optionsJson, PublicOrigin, PublicHost),
            }),
        };
        again.Headers.Add(HeaderNames.Cookie, $"{PasskeyCookie.Name}={ceremony}");
        (await replay.SendAsync(again)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Both_second_factors_or_a_bad_label_are_400_and_store_nothing()
    {
        using var browser = PublicClient(StartInternet());
        using var passkey = new SoftwarePasskey();
        var credential = passkey.Register(await StartAsync(browser), PublicOrigin, PublicHost);

        var both = await browser.PostAsJsonAsync(SetupPath, new
        {
            password = Password, setupCode = SetupCode(), enrolmentId = "abc", totpCode = AnyTotpCode, passkeyLabel = Label, passkeyCredential = credential,
        });
        both.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var badLabel = await browser.PostAsJsonAsync(SetupPath, new
        {
            password = Password, setupCode = SetupCode(), passkeyLabel = "bad\u0007", passkeyCredential = credential,
        });
        badLabel.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await browser.PostAsJsonAsync(SetupPath, new { password = Password, setupCode = SetupCode() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_bad_label_with_a_wrong_setup_code_is_403_and_counts_as_a_wrong_code()
    {
        using var browser = PublicClient(StartInternet());
        using var passkey = new SoftwarePasskey();
        var credential = passkey.Register(await StartAsync(browser), PublicOrigin, PublicHost);

        var refused = await browser.PostAsJsonAsync(SetupPath, new
        {
            password = Password, setupCode = WrongSetupCode, passkeyLabel = "bad\u0007", passkeyCredential = credential,
        });

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await using var check = TestDatabase.CreateContext();
        (await check.SignInEvents.CountAsync(row => row.Outcome == SignInEventOutcome.Failed)).ShouldBe(1);
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_app_way_of_the_setup_works_as_before()
    {
        using var browser = PublicClient(StartInternet());

        var start = await browser.PostAsJsonAsync(SetupAuthenticatorPath, new { setupCode = SetupCode() });

        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await browser.PostAsJsonAsync(SetupPath, new { password = Password, setupCode = SetupCode() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_owner_without_the_app_survives_a_restart_and_signs_in_with_the_passkey_or_a_recovery_code()
    {
        var (passkey, codes) = await SetUpWithPasskeyAsync();
        _factory!.Dispose();
        using var restarted = PublicClient(StartInternet());

        using var phone = PublicClient(_factory!);
        (await PasskeySignInAsync(phone, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await restarted.PostAsJsonAsync(LoginPath, new { password = Password, totpCode = AnyTotpCode })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await restarted.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await restarted.PostAsJsonAsync(LoginPath, new { password = Password, recoveryCode = codes[0] })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        passkey.Dispose();
    }

    [Test]
    public async Task An_owner_without_the_app_renews_the_recovery_codes_and_sees_how_many_are_left()
    {
        var (passkey, _) = await SetUpWithPasskeyAsync();
        using var phone = PublicClient(_factory!);
        (await PasskeySignInAsync(phone, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var status = JsonDocument.Parse(await phone.GetStringAsync(StatusPath)).RootElement;
        status.GetProperty("totpEnabled").GetBoolean().ShouldBeFalse();
        status.GetProperty("recoveryCodesLeft").GetInt32().ShouldBe(RecoveryCodeDefaults.Count);
        status.GetProperty("replaceNeedsCurrentCode").GetBoolean().ShouldBeFalse();
        var renewed = await phone.PostAsync(RecoveryCodesPath, null);
        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await renewed.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes").GetArrayLength()
            .ShouldBe(RecoveryCodeDefaults.Count);
        passkey.Dispose();
    }

    [Test]
    public async Task An_owner_without_the_app_cannot_remove_the_last_passkey_but_one_of_two()
    {
        var (passkey, _) = await SetUpWithPasskeyAsync();
        using var phone = PublicClient(_factory!);
        (await PasskeySignInAsync(phone, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var first = JsonDocument.Parse(await phone.GetStringAsync(PasskeysPath)).RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();

        (await phone.DeleteAsync($"{PasskeysPath}/{first}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var second = new SoftwarePasskey();
        var options = await phone.PostAsync(RegistrationOptionsPath, null);
        var credential = second.Register(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost);
        (await phone.PostAsync(PasskeysPath, JsonContent.Create(new { label = "Telefon", credential }))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await phone.DeleteAsync($"{PasskeysPath}/{first}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(1);
        passkey.Dispose();
    }

    [Test]
    public async Task A_recovery_session_only_announces_the_app_and_the_owners_passkey_cancels_it()
    {
        var (passkey, codes) = await SetUpWithPasskeyAsync();
        using var stranger = PublicClient(_factory!);
        (await stranger.PostAsJsonAsync(LoginPath, new { password = Password, recoveryCode = codes[0] })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await stranger.PostAsync(TotpEnrolmentPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await stranger.PostAsync(RecoveryCodesPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var anonymous = PublicClient(_factory!);
        (await anonymous.PostAsJsonAsync(CancelWithCodePath, new { code = AnyTotpCode })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var owner = PublicClient(_factory!);
        (await PasskeySignInAsync(owner, passkey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonDocument.Parse(await owner.GetStringAsync(PendingPath)).RootElement.GetProperty("changes").GetArrayLength().ShouldBe(0);
        (await stranger.GetAsync(StatusPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        passkey.Dispose();
    }

    private DistillApiFactory StartInternet()
    {
        _factory = new DistillApiFactory(
            services => services.AddSingleton<TimeProvider>(_time),
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        return _factory;
    }

    private string SetupCode() => File.ReadAllText(Path.Combine(_folder, SetupCodeRules.FileName)).Trim();

    private async Task<(SoftwarePasskey Passkey, IReadOnlyList<string> Codes)> SetUpWithPasskeyAsync()
    {
        using var browser = PublicClient(StartInternet());
        var passkey = new SoftwarePasskey();
        var setup = await SetupWithPasskeyAsync(browser, passkey.Register(await StartAsync(browser), PublicOrigin, PublicHost));
        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        var codes = JsonDocument.Parse(await setup.Content.ReadAsStringAsync()).RootElement.GetProperty("recoveryCodes").EnumerateArray()
            .Select(code => code.GetString()!).ToList();
        return (passkey, codes);
    }

    private async Task<string> StartAsync(HttpClient browser)
    {
        var options = await browser.PostAsJsonAsync(SetupPasskeyOptionsPath, new { setupCode = SetupCode() });
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await options.Content.ReadAsStringAsync();
    }

    private Task<HttpResponseMessage> SetupWithPasskeyAsync(HttpClient browser, JsonObject credential) =>
        browser.PostAsJsonAsync(SetupPath, new { password = Password, setupCode = SetupCode(), passkeyLabel = $"  {Label}  ", passkeyCredential = credential });

    private static async Task<HttpResponseMessage> PasskeySignInAsync(HttpClient client, SoftwarePasskey passkey)
    {
        var options = await client.PostAsync(SignInOptionsPath, null);
        options.StatusCode.ShouldBe(HttpStatusCode.OK);
        var credential = passkey.Assert(await options.Content.ReadAsStringAsync(), PublicOrigin, PublicHost, true);
        return await client.PostAsync(SignInPath, JsonContent.Create(new { credential }));
    }

    private static HttpClient PublicClient(DistillApiFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }
}
