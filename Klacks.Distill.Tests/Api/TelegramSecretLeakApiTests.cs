// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Runs full sign-ins through every Telegram route (success with the two-step password, three wrong codes, a wrong password, expiry,
/// cancel, a duplicate account, a renewal by another Telegram user, a parallel renewal refused with 409, a renewal whose old session is
/// logged out and one whose old-session log-out fails, a sign-in whose session may remain, the periodic sweep of an abandoned sign-in,
/// a refused and a malformed start) over the fake Telegram, and once the sign-in routes through the real wrapper over a scripted client
/// (a wrong code, the password step, a password that cannot be computed, a created account, a resend and a failing resend, a failing
/// code request with its own error text, a renewal with the old session logged out, a cancel; and, in a test of its own, a flood answer
/// on a start, a connection test, a flood answer on a connection test and a removal), and scans every response (headers,
/// content headers and body), every log line with its exception text, every exception message and the string form of every sign-in object for the
/// api_hash, the phone number (as typed, normalised and as bare digits), the login codes, the two-step passwords, Telegram's code hash
/// and the session bytes (the first, now replaced, session and both renewed ones, also as hex and base64url), each also percent-encoded,
/// as base64url and hex of its text and in any letter case (<see cref="SecretLeakScan"/>). The signed-in user's first name may appear only in the account list's user name, the other user's never.
/// The stored secret must not show the api_hash or the session in clear. The sign-in state header holds only one of its two fixed values.
/// </summary>
[TestFixture]
public class TelegramSecretLeakApiTests
{
    private const string Path = "/api/telegram-sign-ins";
    private const string ApiHash = "a1b2c3d4e5f60718293a4b5c6d7e8f90";
    private const string Phone = "+41 79 555 01 87";
    private const string NormalizedPhone = "+41795550187";
    private const string PhoneDigits = "41795550187";
    private const string PhoneLocalDigits = "795550187";
    private const string WrongCodeOne = "5550913377";
    private const string WrongCodeTwo = "5550913388";
    private const string WrongCodeThree = "5550913399";
    private const string PasswordCode = "2468013579";
    private const string DirectCode = "1357924680";
    private const string FailingCode = "9753108642";
    private const string RemoteLogoutHeader = "X-Distill-Remote-Logout";
    private const string SignInHeader = "X-Distill-Sign-In";
    private const string WrongPassword = "wrong-two-step-marker-1d2e";
    private const string RightPassword = "right-two-step-marker-3f4a";
    private const string CodeHash = "phone-code-hash-marker-5b6c";
    private const string FirstName = "Firstname-marker-7c1d";
    private const string OtherFirstName = "Othername-marker-2b9e";
    private const long OtherUserId = 5555;
    private const string AspNetCoreCategory = "Microsoft.AspNetCore";
    private const string ResentCodeHash = "phone-code-hash-marker-9e0f";
    private const string SendCodeErrorMarker = "TELEGRAM_SEND_CODE_ERROR_MARKER_6a3d";
    private const string ResendErrorMarker = "TELEGRAM_RESEND_ERROR_MARKER_1c7b";
    private const int BadRequest = 400;
    private const int Unauthorized = 401;
    private const int NoNumber = -1;
    private const int FloodCode = 420;
    private const int FloodSeconds = 30;
    private const string SignInFloodMarker = "TELEGRAM_SIGN_IN_FLOOD_MARKER_4e2a";
    private const string TestFloodMarker = "TELEGRAM_TEST_FLOOD_MARKER_8d5c";
    private static readonly byte[] Session = [201, 202, 203, 204, 205, 206, 207, 208];
    private static readonly byte[] RenewedSession = [211, 212, 213, 214, 215, 216, 217, 218];
    private static readonly byte[] ThirdSession = [221, 222, 223, 224, 225, 226, 227, 228];
    private static readonly string?[] TraceCategories = [null, AspNetCoreCategory, "Microsoft.EntityFrameworkCore", "Klacks"];

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown() => await TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task No_secret_of_the_sign_in_appears_in_a_response_a_log_line_an_exception_or_a_string_form()
    {
        var time = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero));
        var world = new FakeTelegram
        {
            SessionAfterConnect = Session,
            Self = new TelegramSelf(FakeTelegram.SelfUserId, FirstName, "87"),
            SendCode = _ => new TelegramSentCode(CodeHash, TelegramCodeDelivery.App, false),
            SignIn = code => code switch
            {
                PasswordCode => TelegramAuthorizationStep.PasswordRequired,
                DirectCode => TelegramAuthorizationStep.Authorized,
                FailingCode => throw new TelegramCallException(TelegramErrorKind.SignInFailed),
                _ => throw new TelegramCallException(TelegramErrorKind.CodeInvalid),
            },
            CheckPassword = password => password == RightPassword
                ? TelegramAuthorizationStep.Authorized
                : throw new TelegramCallException(TelegramErrorKind.PasswordInvalid),
        };
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(new FakeTelegramConnectionFactory(world));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(time);
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                foreach (var category in TraceCategories)
                {
                    logging.AddFilter(category, LogLevel.Trace);
                }
            });
        });
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var wrongCodes = await StartAsync(client, responses);
        foreach (var code in new[] { WrongCodeOne, WrongCodeTwo, WrongCodeThree, DirectCode })
        {
            responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{wrongCodes}/code", new { code })));
        }

        var success = await StartAsync(client, responses);
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{success}/code", new { code = PasswordCode })));
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{success}/password", new { password = WrongPassword })));
        var created = await client.PostAsJsonAsync($"{Path}/{success}/password", new { password = RightPassword });
        var createdText = await Collect(created);
        responses.Add(createdText);
        var accountId = JsonDocument.Parse(createdText[createdText.IndexOf('{')..]).RootElement.GetProperty("accountId").GetGuid();

        var cancelled = await StartAsync(client, responses);
        responses.Add(await Collect(await client.PostAsync($"{Path}/{cancelled}/cancel", null)));

        var expired = await StartAsync(client, responses);
        time.Advance(TimeSpan.FromHours(1));
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{expired}/code", new { code = DirectCode })));

        var duplicate = await StartAsync(client, responses);
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{duplicate}/code", new { code = DirectCode })));

        world.Self = new TelegramSelf(OtherUserId, OtherFirstName, "13");
        var renewal = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = Phone });
        var renewalText = await Collect(renewal);
        responses.Add(renewalText);
        var renewalId = JsonDocument.Parse(renewalText[renewalText.IndexOf('{')..]).RootElement.GetProperty("signInId").GetGuid();
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{renewalId}/code", new { code = DirectCode })));
        responses.Add(await Collect(await client.PostAsJsonAsync($"{Path}/{renewalId}/code/resend", new { })));

        world.Self = new TelegramSelf(FakeTelegram.SelfUserId, FirstName, "87");
        world.SessionAfterConnect = RenewedSession;
        var parallel = await RenewAsync(client, accountId, responses);
        var refusedParallel = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = Phone });
        refusedParallel.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
        responses.Add(await Collect(refusedParallel));
        var renewedDone = await client.PostAsJsonAsync($"{Path}/{parallel}/code", new { code = DirectCode });
        renewedDone.Headers.GetValues(RemoteLogoutHeader).Single().ShouldBe("done");
        responses.Add(await Collect(renewedDone));

        world.SessionAfterConnect = ThirdSession;
        var failedLogOut = await RenewAsync(client, accountId, responses);
        world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);
        var renewedFailed = await client.PostAsJsonAsync($"{Path}/{failedLogOut}/code", new { code = DirectCode });
        renewedFailed.Headers.GetValues(RemoteLogoutHeader).Single().ShouldBe("failed");
        responses.Add(await Collect(renewedFailed));

        var mayRemain = await RenewAsync(client, accountId, responses);
        var mayRemainResponse = await client.PostAsJsonAsync($"{Path}/{mayRemain}/code", new { code = FailingCode });
        (await mayRemainResponse.Content.ReadAsStringAsync()).ShouldBe("{\"kind\":\"SessionMayRemain\"}");
        responses.Add(await Collect(mayRemainResponse));
        world.LogOutFailure = null;

        var abandoned = await StartAsync(client, responses);
        time.Advance(TimeSpan.FromHours(1));
        await factory.Services.GetRequiredService<IPendingTelegramSignInStore>().SweepExpiredAsync(time.GetUtcNow().UtcDateTime);
        world.DisposeCalls[abandoned].ShouldBe(1);

        world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.PhoneNumberInvalid));
        responses.Add(await Collect(await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = Phone })));
        responses.Add(await Collect(await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash + "x", phoneNumber = Phone })));
        responses.Add(await Collect(await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = PhoneDigits })));
        responses.Add(await Collect(await client.PostAsync(
            Path, new StringContent("{\"apiHash\":\"" + ApiHash + "\",\"phoneNumber\":" + NormalizedPhone + "}", Encoding.UTF8, "application/json"))));
        var list = await client.GetStringAsync("/api/source-accounts");

        var signInStates = responses
            .SelectMany(response => response.Split('\n'))
            .Where(line => line.StartsWith(SignInHeader + ":", StringComparison.OrdinalIgnoreCase))
            .Select(line => line[(SignInHeader.Length + 1)..].Trim())
            .ToList();
        signInStates.ShouldNotBeEmpty();
        signInStates.ShouldAllBe(value => value == "waiting" || value == "ended");

        var stringForms = StringForms(world);
        var secrets = new[]
        {
            ("Telegram api_hash", ApiHash), ("Telegram session", Convert.ToBase64String(Session)),
            ("Telegram session without padding", Convert.ToBase64String(Session).TrimEnd('=')),
            ("Telegram renewed session", Convert.ToBase64String(RenewedSession).TrimEnd('=')),
            ("Telegram third session", Convert.ToBase64String(ThirdSession).TrimEnd('=')),
            ("Telegram session as hex", Convert.ToHexString(Session)), ("Telegram session as base64url", Base64Url.EncodeToString(Session)),
            ("Telegram renewed session as hex", Convert.ToHexString(RenewedSession)),
            ("Telegram third session as hex", Convert.ToHexString(ThirdSession)),
            ("Telegram phone number as typed", Phone), ("Telegram phone number normalised", NormalizedPhone),
            ("Telegram phone digits", PhoneDigits), ("Telegram local phone digits", PhoneLocalDigits),
            ("Telegram wrong code one", WrongCodeOne), ("Telegram wrong code two", WrongCodeTwo),
            ("Telegram wrong code three", WrongCodeThree), ("Telegram code", PasswordCode), ("Telegram direct code", DirectCode),
            ("Telegram failing code", FailingCode),
            ("Telegram two-step password", RightPassword), ("Telegram wrong password", WrongPassword), ("Telegram code hash", CodeHash),
            ("other Telegram user's first name", OtherFirstName),
        };
        SecretLeakScan.FindLeak([.. secrets, ("Telegram first name", FirstName)], [], [.. responses, .. stringForms], factory.Logs.Entries)
            .ShouldBeNull();
        SecretLeakScan.FindLeak(secrets, [], [list], []).ShouldBeNull();
        list.ShouldContain($"{FirstName} (…87)");
        factory.Logs.Entries.ShouldContain(entry => entry.Category.StartsWith(AspNetCoreCategory, StringComparison.Ordinal));
        world.LoggedOutPacingKeys.ShouldBe([duplicate, renewalId, accountId]);
        world.OpenConnections.ShouldBe(0);

        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.AsNoTracking().SingleAsync();
        stored.ProtectedSecret.ShouldNotContain(ApiHash);
        stored.ProtectedSecret.ShouldNotContain(Convert.ToBase64String(Session).TrimEnd('='));
        stored.ProtectedSecret.ShouldNotContain(Convert.ToBase64String(ThirdSession).TrimEnd('='));
        stored.UserName.ShouldBe($"{FirstName} (…87)");
    }

    [Test]
    public async Task No_secret_or_telegram_error_text_leaves_the_sign_in_routes_through_the_real_wrapper()
    {
        var time = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        var self = new TL.User { id = FakeTelegram.SelfUserId, first_name = FirstName, phone = PhoneDigits, access_hash = 1 };
        var script = new TelegramScript()
            .Answer<TL.Methods.Auth_SendCode>(_ => SentCode(CodeHash))
            .Answer<TL.Methods.Auth_SendCode>(_ => SentCode(CodeHash))
            .Answer<TL.Methods.Auth_SendCode>(_ => SentCode(CodeHash))
            .Fail<TL.Methods.Auth_SendCode>(new TL.RpcException(BadRequest, SendCodeErrorMarker, NoNumber))
            .Answer<TL.Methods.Auth_SendCode>(_ => SentCode(CodeHash))
            .Answer<TL.Methods.Auth_ResendCode>(_ => SentCode(ResentCodeHash))
            .Fail<TL.Methods.Auth_ResendCode>(new TL.RpcException(BadRequest, ResendErrorMarker, NoNumber))
            .Fail<TL.Methods.Auth_SignIn>(new TL.RpcException(BadRequest, "PHONE_CODE_INVALID", NoNumber))
            .Fail<TL.Methods.Auth_SignIn>(new TL.RpcException(Unauthorized, "SESSION_PASSWORD_NEEDED", NoNumber))
            .Answer<TL.Methods.Auth_SignIn>(_ => new TL.Auth_Authorization { user = self })
            .Answer<TL.Methods.Account_GetPassword>(_ => new TL.Account_Password())
            .Answer<TL.Methods.Users_GetUsers>(_ => new TL.UserBase[] { self })
            .Answer<TL.Methods.Auth_LogOut>(_ => new TL.Auth_LoggedOut());
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(provider =>
                new ScriptedTelegramConnectionFactory(script, provider.GetRequiredService<ILogger<WTelegramConnection>>()));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(time);
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                foreach (var category in TraceCategories)
                {
                    logging.AddFilter(category, LogLevel.Trace);
                }
            });
        });
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var withPassword = await StartAsync(client, responses);
        var wrongCode = await client.PostAsJsonAsync($"{Path}/{withPassword}/code", new { code = WrongCodeOne });
        var passwordNeeded = await client.PostAsJsonAsync($"{Path}/{withPassword}/code", new { code = PasswordCode });
        var passwordFailed = await client.PostAsJsonAsync($"{Path}/{withPassword}/password", new { password = RightPassword });
        var direct = await StartAsync(client, responses);
        var created = await client.PostAsJsonAsync($"{Path}/{direct}/code", new { code = DirectCode });
        var resent = await StartAsync(client, responses);
        time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        var resendDone = await client.PostAsync($"{Path}/{resent}/code/resend", null);
        time.Advance(TimeSpan.FromSeconds(TelegramDefaults.CodeResendAfterSeconds));
        var resendFailed = await client.PostAsync($"{Path}/{resent}/code/resend", null);
        var startFailed = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = Phone });
        var createdText = await Collect(created);
        var accountId = JsonDocument.Parse(createdText[createdText.IndexOf('{')..]).RootElement.GetProperty("accountId").GetGuid();
        var firstSession = StoredSession(factory, accountId);
        var renewal = await RenewAsync(client, accountId, responses);
        var renewed = await client.PostAsJsonAsync($"{Path}/{renewal}/code", new { code = DirectCode });
        var cancelled = await StartAsync(client, responses);
        var cancel = await client.PostAsync($"{Path}/{cancelled}/cancel", null);

        wrongCode.StatusCode.ShouldBe(System.Net.HttpStatusCode.UnprocessableEntity);
        passwordNeeded.StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        passwordFailed.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadGateway);
        created.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
        resendDone.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        resendFailed.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadGateway);
        startFailed.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadGateway);
        renewed.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        renewed.Headers.GetValues(RemoteLogoutHeader).Single().ShouldBe("done");
        cancel.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        foreach (var response in new[] { wrongCode, passwordNeeded, passwordFailed, resendDone, resendFailed, startFailed, renewed, cancel })
        {
            responses.Add(await Collect(response));
        }

        responses.Add(createdText);
        script.Sent.OfType<TL.Methods.Auth_SendCode>().ShouldAllBe(request => request.api_hash == ApiHash && request.phone_number == NormalizedPhone);
        script.Sent.OfType<TL.Methods.Auth_SignIn>().Select(request => request.phone_code)
            .ShouldBe([WrongCodeOne, PasswordCode, DirectCode, DirectCode]);
        script.Sent.ShouldContain(request => request is TL.Methods.Account_GetPassword);
        var renewedSession = StoredSession(factory, accountId);
        renewedSession.ShouldNotBe(firstSession);
        var secrets = new[]
        {
            ("Telegram api_hash", ApiHash), ("Telegram library session", firstSession),
            ("Telegram library session without padding", firstSession.TrimEnd('=')),
            ("Telegram renewed library session", renewedSession.TrimEnd('=')),
            ("Telegram library session as hex", HexOf(firstSession)), ("Telegram renewed library session as hex", HexOf(renewedSession)),
            ("Telegram phone number as typed", Phone), ("Telegram phone number normalised", NormalizedPhone),
            ("Telegram phone digits", PhoneDigits), ("Telegram local phone digits", PhoneLocalDigits),
            ("Telegram wrong code", WrongCodeOne), ("Telegram code", PasswordCode), ("Telegram direct code", DirectCode),
            ("Telegram two-step password", RightPassword), ("Telegram code hash", CodeHash), ("Telegram resent code hash", ResentCodeHash),
            ("Telegram error text of the code request", SendCodeErrorMarker), ("Telegram error text of the resend", ResendErrorMarker),
        };
        SecretLeakScan.FindLeak([.. secrets, ("Telegram first name", FirstName)], [], [.. responses, .. factory.Logs.Exceptions], factory.Logs.Entries)
            .ShouldBeNull();
        factory.Logs.Entries.ShouldContain(entry => entry.Category.Contains(nameof(WTelegramConnection), StringComparison.Ordinal));
    }

    [Test]
    public async Task No_secret_or_telegram_error_text_leaves_a_flood_answer_the_connection_test_or_the_removal_through_the_real_wrapper()
    {
        var time = new AdjustableTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        var self = new TL.User { id = FakeTelegram.SelfUserId, first_name = FirstName, phone = PhoneDigits, access_hash = 1 };
        var script = new TelegramScript()
            .Answer<TL.Methods.Auth_SendCode>(_ => SentCode(CodeHash))
            .Fail<TL.Methods.Auth_SendCode>(new TL.RpcException(FloodCode, SignInFloodMarker, FloodSeconds))
            .Answer<TL.Methods.Auth_SignIn>(_ => new TL.Auth_Authorization { user = self })
            .Answer<TL.Methods.Users_GetUsers>(_ => new TL.UserBase[] { self })
            .Answer<TL.Methods.Users_GetUsers>(_ => new TL.UserBase[] { self })
            .Fail<TL.Methods.Users_GetUsers>(new TL.RpcException(FloodCode, TestFloodMarker, FloodSeconds))
            .Answer<TL.Methods.Auth_LogOut>(_ => new TL.Auth_LoggedOut());
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory>(provider =>
                new ScriptedTelegramConnectionFactory(script, provider.GetRequiredService<ILogger<WTelegramConnection>>()));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(time);
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Trace);
                foreach (var category in TraceCategories)
                {
                    logging.AddFilter(category, LogLevel.Trace);
                }
            });
        });
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var direct = await StartAsync(client, responses);
        var created = await client.PostAsJsonAsync($"{Path}/{direct}/code", new { code = DirectCode });
        var createdText = await Collect(created);
        var accountId = JsonDocument.Parse(createdText[createdText.IndexOf('{')..]).RootElement.GetProperty("accountId").GetGuid();
        var session = StoredSession(factory, accountId);
        var flooded = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = Phone });
        var tested = await client.PostAsync($"/api/source-accounts/{accountId}/test", null);
        var testFlooded = await client.PostAsync($"/api/source-accounts/{accountId}/test", null);
        var removed = await client.DeleteAsync($"/api/source-accounts/{accountId}");

        created.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
        flooded.StatusCode.ShouldBe(System.Net.HttpStatusCode.TooManyRequests);
        flooded.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(FloodSeconds));
        tested.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        (await tested.Content.ReadAsStringAsync()).ShouldContain(nameof(SourceConnectionTestKind.Connected));
        (await testFlooded.Content.ReadAsStringAsync()).ShouldContain(nameof(SourceConnectionTestKind.TelegramFloodWait));
        removed.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        removed.Headers.GetValues(RemoteLogoutHeader).Single().ShouldBe("done");
        script.Sent.ShouldContain(request => request is TL.Methods.Auth_LogOut);
        responses.Add(createdText);
        foreach (var response in new[] { flooded, tested, testFlooded, removed })
        {
            responses.Add(await Collect(response));
        }

        var secrets = new[]
        {
            ("Telegram api_hash", ApiHash), ("Telegram library session", session),
            ("Telegram library session without padding", session.TrimEnd('=')), ("Telegram library session as hex", HexOf(session)),
            ("Telegram phone number as typed", Phone), ("Telegram phone number normalised", NormalizedPhone),
            ("Telegram phone digits", PhoneDigits), ("Telegram local phone digits", PhoneLocalDigits),
            ("Telegram direct code", DirectCode), ("Telegram code hash", CodeHash),
            ("Telegram error text of the sign-in flood", SignInFloodMarker), ("Telegram error text of the test flood", TestFloodMarker),
        };
        SecretLeakScan.FindLeak([.. secrets, ("Telegram first name", FirstName)], [], [.. responses, .. factory.Logs.Exceptions], factory.Logs.Entries)
            .ShouldBeNull();
        factory.Logs.Entries.ShouldContain(entry => entry.Category.Contains(nameof(TelegramAccountSession), StringComparison.Ordinal));
        factory.Logs.Entries.ShouldContain(entry => entry.Category.Contains(nameof(StartTelegramSignInCommandHandler), StringComparison.Ordinal));
    }

    private static string HexOf(string base64) => Convert.ToHexString(Convert.FromBase64String(base64));

    private static TL.Auth_SentCode SentCode(string codeHash) => new() { phone_code_hash = codeHash, type = new TL.Auth_SentCodeTypeApp() };

    private static string StoredSession(DistillApiFactory factory, Guid accountId)
    {
        using var context = TestDatabase.CreateContext();
        var stored = context.SourceAccounts.AsNoTracking().Single(account => account.Id == accountId);
        TelegramStoredSecret.TryParse(factory.Services.GetRequiredService<ISecretProtector>().Unprotect(stored.ProtectedSecret), out var secret)
            .ShouldBeTrue();
        return Convert.ToBase64String(secret!.Session);
    }

    private static async Task<Guid> StartAsync(HttpClient client, List<string> responses)
    {
        var started = await client.PostAsJsonAsync(Path, new { apiId = "12345", apiHash = ApiHash, phoneNumber = Phone });
        var text = await Collect(started);
        responses.Add(text);
        return JsonDocument.Parse(text[text.IndexOf('{')..]).RootElement.GetProperty("signInId").GetGuid();
    }

    private static async Task<Guid> RenewAsync(HttpClient client, Guid accountId, List<string> responses)
    {
        var started = await client.PostAsJsonAsync($"{Path}/accounts/{accountId}", new { phoneNumber = Phone });
        var text = await Collect(started);
        responses.Add(text);
        return JsonDocument.Parse(text[text.IndexOf('{')..]).RootElement.GetProperty("signInId").GetGuid();
    }

    private static List<string> StringForms(FakeTelegram world)
    {
        var input = new TelegramSignInInput { ApiId = "12345", ApiHash = ApiHash, PhoneNumber = Phone };
        var forms = new List<object>
        {
            input, new TelegramRenewSignInInput { PhoneNumber = Phone }, new TelegramCodeInput { Code = DirectCode },
            new TelegramPasswordInput { Password = RightPassword },
            new StartTelegramSignInCommand(input, null, Phone), new StartTelegramSignInCommand(null, Guid.NewGuid(), Phone),
            new SubmitTelegramCodeCommand(Guid.NewGuid(), DirectCode), new SubmitTelegramPasswordCommand(Guid.NewGuid(), RightPassword),
            new TelegramSentCode(CodeHash, TelegramCodeDelivery.App, false),
            new TelegramStoredSecret(ApiHash, Convert.ToBase64String(Session)),
            new TelegramSelf(OtherUserId, OtherFirstName, "13"),
            new PendingTelegramSignIn { ApiHash = ApiHash, PhoneNumber = NormalizedPhone, PhoneCodeHash = CodeHash },
        };
        forms.AddRange(world.Requests);
        var texts = forms.Select(form => form.ToString() ?? string.Empty).ToList();
        texts.AddRange(Enum.GetValues<TelegramErrorKind>().Select(kind => new TelegramCallException(kind, 60).Message));
        return texts;
    }

    private static async Task<string> Collect(HttpResponseMessage response) =>
        string.Join("\n", response.Headers.Concat(response.Content.Headers).Select(header => $"{header.Key}: {string.Join(",", header.Value)}"))
        + "\n" + await response.Content.ReadAsStringAsync();
}
