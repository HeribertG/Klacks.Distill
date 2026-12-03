// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Architecture;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using static Klacks.Distill.Tests.Integration.OwnerNotificationTestKit;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The log-leak test of the owner notifications. A real application with the bot service replaced by a scripted stand-in runs with
/// every logger on Trace (every category, <c>System.Net.Http</c> included) through saving the bot (accepted, rejected, unreachable),
/// pairing (a start command with the right code, other text, a first name), delivery (success, 401, 403, 429, 500, a timeout, a lost
/// connection, an answer that is no JSON), the test message and a request the guard refuses; each path proves it ran (the recorded
/// call and its outcome) before the scan, which looks for the marker in the token, the chat id, the pairing code, the inbound text, a
/// first name, the error description of the bot service and the text of the exceptions it throws, in every log line, exception text
/// and answer body. A control run with the client's own log lines switched back on must show the token in the capture (so the clean
/// result is no blind spot). The string form of every type of the slice is checked with markers in every string and number field (a
/// string form that fails on the half-built instance reads its own members and is therefore not the record default), and a static scan of
/// the slice's source refuses a log call that passes an exception object or names a content placeholder; each rule has a bad sample.
/// </summary>
[TestFixture]
public partial class OwnerNotificationLogLeakTests
{
    private const string InboundMarker = "InboundTextMarker3c8e";
    private const string FirstNameMarker = "FirstNameMarker91ab";
    private const string DescriptionMarker = "DescriptionMarker52d7";
    private const string ExceptionMarker = "ExceptionTextMarker77f0";
    private const string RawAnswerMarker = "RawAnswerMarker18c4";
    private const string GetMe = "getMe";
    private const string GetUpdates = "getUpdates";
    private const string SendMessage = "sendMessage";
    private const string DeleteWebhook = "deleteWebhook";
    private const string Base = "/api/owner-notifications";
    private const string SettingsPath = Base + "/settings";
    private const string PairingPath = Base + "/pairing";
    private const string CheckPath = Base + "/pairing/check";
    private const string ConfirmPath = Base + "/pairing/confirm";
    private const string TestPath = Base + "/test";
    private const string OpenPath = Base + "/open";
    private const string BotClientLogCategory = "System.Net.Http.HttpClient.owner-notification-bot";
    private const string SliceFolder = "OwnerNotifications";
    private const string ShortToken = "12345:ShortTokenWithTokmarker9f31x";
    private const int NoonHour = 12;
    private const int RetryAfterSeconds = 30;
    private const int GateAdvanceMinutes = 5;
    private const int MinimumFiles = 30;
    private const int MinimumLogCalls = 10;
    private const int MinimumTypes = 25;
    private const int ExpectedGetMeCalls = 4;
    private const int ExpectedGetUpdatesCalls = 2;
    private const string StringMarker = "ToStringMarker4e6a";

    private static readonly DateTime Day = new(2026, 12, 3, NoonHour, 0, 0, DateTimeKind.Utc);

    private static readonly (string Kind, string Value)[] Secrets =
    [
        ("token", Token), ("token marker", TokenMarker), ("chat id", ChatId.ToString()), ("inbound text", InboundMarker),
        ("first name", FirstNameMarker), ("error description", DescriptionMarker), ("exception text", ExceptionMarker),
        ("answer text", RawAnswerMarker),
    ];

    private readonly List<(string Method, string Body)> _calls = [];
    private readonly List<string> _bodies = [];
    private readonly ManualTimeProvider _gateTime = new(DateTimeOffset.UtcNow);
    private MovableClock _clock = null!;
    private FuncHttpMessageHandler _bot = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private Func<string, Task<HttpResponseMessage>> _answer = null!;
    private string _code = string.Empty;

    public enum DeliveryPath
    {
        Delivered,
        Unauthorized,
        Forbidden,
        TooManyRequests,
        ServerError,
        Timeout,
        ConnectionFailure,
        ConnectFailure,
        NotJson,
    }

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new MovableClock(Day);
        _bot = new FuncHttpMessageHandler(async (request, _) =>
        {
            var method = request.RequestUri!.AbsolutePath.Split('/')[^1];
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync();
            lock (_calls)
            {
                _calls.Add((method, body));
            }

            return await _answer(method);
        });
        _factory = new DistillApiFactory(services =>
        {
            Overrides(_clock, _bot, traceLogs: true)(services);
            services.RemoveAll<OwnerNotificationTestGate>();
            services.AddSingleton(new OwnerNotificationTestGate(_gateTime));
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        _bot.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory.Logs.Clear();
        _calls.Clear();
        _bodies.Clear();
        _clock.UtcNow = Day;
        _gateTime.Advance(TimeSpan.FromMinutes(GateAdvanceMinutes));
        _code = string.Empty;
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, SendAnswer));
    }

    [Test]
    public async Task Saving_the_bot_and_pairing_leave_no_marker()
    {
        _answer = method => Task.FromResult(method == GetMe ? Json(HttpStatusCode.OK, IdentityAnswer()) : Json(HttpStatusCode.OK, SendAnswer));
        (await PutAsync(Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, ErrorAnswer(HttpStatusCode.Unauthorized)));
        (await PutAsync(Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _answer = _ => throw new HttpRequestException(HttpRequestError.NameResolutionError, Hostile(), new IOException(Hostile()));
        (await PutAsync(Token)).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        _answer = method => Task.FromResult(method == GetMe ? Json(HttpStatusCode.OK, IdentityAnswer()) : Json(HttpStatusCode.OK, SendAnswer));
        (await PutAsync(Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await StartPairingAsync();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, UpdatesAnswer("hello " + InboundMarker)));
        (await CheckAsync()).ShouldBe("Waiting");
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, UpdatesAnswer("/start " + _code)));
        (await CheckAsync()).ShouldBe("Received");
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, ErrorAnswer(HttpStatusCode.Unauthorized)));
        await Send(() => _client.PostAsync(ConfirmPath, null));

        _calls.Count(call => call.Method == GetMe).ShouldBe(ExpectedGetMeCalls);
        _calls.Count(call => call.Method == GetUpdates).ShouldBe(ExpectedGetUpdatesCalls);
        _code.Length.ShouldBe(22);
        ShouldHoldNoSecret();
    }

    [TestCase(DeliveryPath.Delivered, OwnerNotificationChannelState.Ready, true, false)]
    [TestCase(DeliveryPath.Unauthorized, OwnerNotificationChannelState.TokenRejected, false, false)]
    [TestCase(DeliveryPath.Forbidden, OwnerNotificationChannelState.RecipientUnreachable, false, false)]
    [TestCase(DeliveryPath.TooManyRequests, OwnerNotificationChannelState.Ready, false, true)]
    [TestCase(DeliveryPath.ServerError, OwnerNotificationChannelState.Ready, false, true)]
    [TestCase(DeliveryPath.Timeout, OwnerNotificationChannelState.Ready, true, false)]
    [TestCase(DeliveryPath.ConnectionFailure, OwnerNotificationChannelState.Ready, true, false)]
    [TestCase(DeliveryPath.ConnectFailure, OwnerNotificationChannelState.Ready, false, true)]
    [TestCase(DeliveryPath.NotJson, OwnerNotificationChannelState.Ready, true, false)]
    public async Task Every_delivery_path_leaves_no_marker(
        DeliveryPath path, OwnerNotificationChannelState expectedState, bool expectedReported, bool expectedRetryTime)
    {
        await SeedReadyChannelAsync(_factory.Services, Day.AddHours(-1));
        await SeedDueEventAsync();
        _answer = AnswerFor(path);

        await DispatchAsync(_factory.Services, _clock, Day);

        _calls.Count.ShouldBe(1);
        _calls.Single().Method.ShouldBe(SendMessage);
        await using var context = TestDatabase.CreateContext();
        var setting = await context.OwnerNotificationSettings.AsNoTracking().SingleAsync();
        var row = await context.OwnerNotificationEvents.AsNoTracking().SingleAsync();
        setting.ChannelState.ShouldBe(expectedState);
        (row.ReportedUtc is not null).ShouldBe(expectedReported);
        (setting.NextAttemptUtc is not null).ShouldBe(expectedRetryTime);
        ShouldHoldNoSecret();
        _factory.Logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith(BotClientLogCategory, StringComparison.Ordinal));
    }

    [Test]
    public async Task The_test_message_paths_leave_no_marker()
    {
        await SeedReadyChannelAsync(_factory.Services, Day.AddHours(-1));
        (await Send(() => _client.PostAsync(TestPath, null))).StatusCode.ShouldBe(HttpStatusCode.OK);
        _gateTime.Advance(TimeSpan.FromMinutes(GateAdvanceMinutes));
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Forbidden, ErrorAnswer(HttpStatusCode.Forbidden)));
        var refused = await Send(() => _client.PostAsync(TestPath, null));
        _gateTime.Advance(TimeSpan.FromMinutes(GateAdvanceMinutes));
        _answer = _ => throw new HttpRequestException(HttpRequestError.ConnectionError, Hostile(), new IOException(Hostile()));
        await Send(() => _client.GetAsync(OpenPath));

        _calls.Count.ShouldBe(2);
        _calls.ShouldAllBe(call => call.Method == SendMessage);
        refused.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShouldHoldNoSecret();
    }

    [Test]
    public async Task A_request_the_guard_refuses_reaches_no_network_and_names_no_marker()
    {
        var factory = _factory.Services.GetRequiredService<IHttpClientFactory>();
        using var client = factory.CreateClient(TelegramBotApiContract.HttpClientName);

        var refusal = await Should.ThrowAsync<TelegramBotRequestRefusedException>(
            async () => await client.GetAsync(TelegramBotApiContract.BaseUrl + Token + "/" + DeleteWebhook));

        _calls.ShouldBeEmpty();
        refusal.Message.ShouldNotContain(TokenMarker);
        refusal.ToString().ShouldNotContain(TokenMarker);
        ShouldHoldNoSecret();
    }

    [Test]
    public async Task A_stored_token_of_the_wrong_shape_is_refused_without_a_request_and_names_no_marker()
    {
        await SeedReadyChannelAsync(_factory.Services, Day.AddHours(-1), token: ShortToken);
        await SeedDueEventAsync();

        await DispatchAsync(_factory.Services, _clock, Day);

        _calls.ShouldBeEmpty();
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationEvents.AsNoTracking().SingleAsync()).ReportedUtc.ShouldBeNull();
        ShouldHoldNoSecret();
    }

    [Test]
    public async Task The_capture_would_see_the_token_if_the_client_logged_so_the_clean_result_is_no_blind_spot()
    {
        var controlBot = new FuncHttpMessageHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, SendAnswer)));
        await using var control = new DistillApiFactory(services =>
        {
            Overrides(_clock, controlBot, traceLogs: true)(services);
            services.AddHttpClient(TelegramBotApiContract.HttpClientName).AddDefaultLogger();
        });
        _ = control.Services;
        await SeedReadyChannelAsync(control.Services, Day.AddHours(-1));
        await SeedDueEventAsync();

        await DispatchAsync(control.Services, _clock, Day);

        controlBot.Requests.Count.ShouldBe(1);
        control.Logs.Entries.ShouldContain(entry => entry.Category.StartsWith(BotClientLogCategory, StringComparison.Ordinal));
        SecretLeakScan.FindLeak(Secrets, [], [], control.Logs.Entries).ShouldNotBeNull();
        _factory.Logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith(BotClientLogCategory, StringComparison.Ordinal));
    }

    [Test]
    public void The_string_form_of_every_type_of_the_slice_holds_no_field_value()
    {
        var types = SliceTypes().ToList();
        var offenders = new List<string>();
        foreach (var type in types)
        {
            try
            {
                var instance = RuntimeHelpers.GetUninitializedObject(type);
                FillWithMarkers(instance);
                var text = instance.ToString() ?? string.Empty;
                if (text.Contains(StringMarker, StringComparison.Ordinal) || text.Contains(ChatId.ToString(), StringComparison.Ordinal))
                {
                    offenders.Add(type.FullName ?? type.Name);
                }
            }
            catch (NullReferenceException)
            {
            }
            catch (Exception exception)
            {
                offenders.Add($"{type.FullName} ({exception.GetType().Name})");
            }
        }

        types.Count.ShouldBeGreaterThanOrEqualTo(MinimumTypes);
        types.ShouldContain(typeof(BotPairingCandidate));
        types.ShouldContain(typeof(OwnerNotificationSetting));
        types.ShouldContain(typeof(PendingBotPairing));
        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_type_scan_would_catch_a_type_that_prints_a_field()
    {
        var instance = RuntimeHelpers.GetUninitializedObject(typeof(LeakingSample));
        FillWithMarkers(instance);

        instance.ToString().ShouldContain(StringMarker);
    }

    [Test]
    public void No_log_template_of_the_slice_passes_an_exception_object_or_names_a_content_placeholder()
    {
        var files = SliceFiles().ToList();

        var offenders = files
            .SelectMany(path => TemplateViolations(File.ReadAllText(path)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}"))
            .ToList();

        files.Count.ShouldBeGreaterThanOrEqualTo(MinimumFiles);
        files.Sum(path => AssistantLogStatementRules.LogCallCount(File.ReadAllText(path))).ShouldBeGreaterThanOrEqualTo(MinimumLogCalls);
        offenders.ShouldBeEmpty();
    }

    [TestCase("logger.LogError(exception, \"The send failed\");", "exception")]
    [TestCase("logger.LogWarning(ex , \"The send failed\");", "exception")]
    [TestCase("_logger.LogInformation(innerException, \"The send failed\");", "exception")]
    [TestCase("logger.LogInformation(\"Sent to {ChatId}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Sent with {Token}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Called {Url}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Wrote {Text}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Paired with {Code}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Answer {Body}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Answer {body}\", id);", "placeholder")]
    [TestCase("logger.LogInformation(\"Wrote {Text,10}\", id);", "placeholder")]
    public void The_template_scan_detects(string source, string reason)
    {
        var violations = TemplateViolations(source);

        violations.ShouldNotBeEmpty();
        violations.ShouldContain(violation => violation.Contains(reason, StringComparison.OrdinalIgnoreCase));
    }

    [TestCase("logger.LogInformation(\"Delivery ended ({Outcome}, {StatusCode})\", outcome, status);")]
    [TestCase("logger.LogWarning(\"Call failed ({ExceptionType})\", exception.GetType().Name);")]
    [TestCase("logger.LogWarning(\"Step {Step} failed ({ExceptionType})\", step, exception.GetType().Name);")]
    public void The_template_scan_leaves_a_clean_log_call_alone(string source)
    {
        TemplateViolations(source).ShouldBeEmpty();
    }

    private static IReadOnlyList<string> TemplateViolations(string source)
    {
        var found = new List<string>(AssistantLogStatementRules.Violations(source));
        if (ExceptionAsFirstArgument().IsMatch(source))
        {
            found.Add("a log call passes an exception object as its first argument");
        }

        foreach (Match placeholder in ContentPlaceholder().Matches(source))
        {
            found.Add($"the placeholder {placeholder.Value} can carry content");
        }

        return found;
    }

    private static IEnumerable<string> SliceFiles() =>
        RepositoryPaths.ApiSourceFiles().Where(path =>
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(SliceFolder)
            || SliceFileName().IsMatch(Path.GetFileName(path)));

    private static IEnumerable<Type> SliceTypes() =>
        typeof(OwnerNotificationDispatcher).Assembly.GetTypes()
            .Where(IsSliceType)
            .Select(type => type.IsGenericTypeDefinition ? type.MakeGenericType(Enumerable.Repeat(typeof(string), type.GetGenericArguments().Length).ToArray()) : type);

    private static bool IsSliceType(Type type) =>
        type.Namespace is { } ns
        && (ns.EndsWith(".Application.OwnerNotifications", StringComparison.Ordinal)
            || ns.EndsWith(".Infrastructure.OwnerNotifications", StringComparison.Ordinal)
            || (SliceNamespace().IsMatch(ns) && SliceTypeName().IsMatch(type.Name)))
        && !type.IsAbstract
        && !type.IsInterface
        && !type.IsEnum
        && !type.IsSubclassOf(typeof(Exception))
        && !type.IsSubclassOf(typeof(Delegate))
        && type.GetCustomAttribute<CompilerGeneratedAttribute>() is null
        && (!type.IsGenericTypeDefinition || type.GetGenericArguments().Length > 0);

    private static void FillWithMarkers(object instance)
    {
        for (var type = instance.GetType(); type is not null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.FieldType == typeof(string))
                {
                    field.SetValue(instance, StringMarker);
                }
                else if (field.FieldType == typeof(long) || field.FieldType == typeof(long?))
                {
                    field.SetValue(instance, ChatId);
                }
            }
        }
    }

    private void ShouldHoldNoSecret()
    {
        var code = _code.Length == 0 ? [] : new[] { ("pairing code", _code) };
        SecretLeakScan.FindLeak(Secrets, code, _bodies, _factory.Logs.Entries).ShouldBeNull();
    }

    private async Task SeedDueEventAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerNotificationEvents.Add(new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(), Kind = OwnerNotificationKind.BudgetUsedUp, SubjectKey = "budget:20261203",
            ConditionSinceUtc = Day.AddHours(-2), DueUtc = Day.AddHours(-2),
        });
        await context.SaveChangesAsync();
    }

    private Func<string, Task<HttpResponseMessage>> AnswerFor(DeliveryPath path) => path switch
    {
        DeliveryPath.Delivered => _ => Task.FromResult(Json(HttpStatusCode.OK, SendAnswer)),
        DeliveryPath.Unauthorized => _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, ErrorAnswer(HttpStatusCode.Unauthorized))),
        DeliveryPath.Forbidden => _ => Task.FromResult(Json(HttpStatusCode.Forbidden, ErrorAnswer(HttpStatusCode.Forbidden))),
        DeliveryPath.TooManyRequests => _ => Task.FromResult(Json(HttpStatusCode.TooManyRequests, ErrorAnswer(HttpStatusCode.TooManyRequests, RetryAfterSeconds))),
        DeliveryPath.ServerError => _ => Task.FromResult(Json(HttpStatusCode.InternalServerError, ErrorAnswer(HttpStatusCode.InternalServerError))),
        DeliveryPath.Timeout => _ => throw new TaskCanceledException(Hostile(), new TimeoutException(Hostile())),
        DeliveryPath.ConnectionFailure => _ => throw new HttpRequestException(HttpRequestError.ConnectionError, Hostile(), new IOException(Hostile())),
        DeliveryPath.ConnectFailure => _ => throw new HttpRequestException(HttpRequestError.ConnectionError, Hostile(), new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionRefused)),
        _ => _ => Task.FromResult(Json(HttpStatusCode.OK, "<html>" + RawAnswerMarker + " " + Token + "</html>")),
    };

    private static string Hostile() => $"{ExceptionMarker} {Token} {ChatId} {InboundMarker} {FirstNameMarker}";

    private static string IdentityAnswer() =>
        $$$"""{"ok":true,"result":{"id":1,"is_bot":true,"first_name":"{{{FirstNameMarker}}}","username":"{{{BotName}}}"}}""";

    private static string ErrorAnswer(HttpStatusCode status, int? retryAfter = null)
    {
        var parameters = retryAfter is { } seconds ? $$$""","parameters":{"retry_after":{{{seconds}}}}""" : string.Empty;
        return $$$"""{"ok":false,"error_code":{{{(int)status}}},"description":"{{{DescriptionMarker}}} {{{Token}}}"{{{parameters}}}}""";
    }

    private string UpdatesAnswer(string text)
    {
        var date = new DateTimeOffset(Day).ToUnixTimeSeconds();
        var update = $$$"""{"update_id":10,"message":{"message_id":1,"date":{{{date}}},"chat":{"id":{{{ChatId}}},"type":"private"},"from":{"id":{{{ChatId}}},"is_bot":false,"first_name":"{{{FirstNameMarker}}}"},"text":"{{{text}}}"}}""";
        return $$$"""{"ok":true,"result":[{{{update}}}]}""";
    }

    private async Task<HttpResponseMessage> PutAsync(string token) =>
        await Send(() => _client.PutAsJsonAsync(SettingsPath, new { telegramEnabled = true, language = "en", botToken = token }));

    private async Task StartPairingAsync()
    {
        var start = await Send(() => _client.PostAsync(PairingPath, null));
        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        var deepLink = JsonDocument.Parse(_bodies[^1]).RootElement.GetProperty("deepLink").GetString()!;
        _code = deepLink[(deepLink.LastIndexOf('=') + 1)..];
    }

    private async Task<string?> CheckAsync()
    {
        await Send(() => _client.PostAsync(CheckPath, null));
        return JsonDocument.Parse(_bodies[^1]).RootElement.GetProperty("state").GetString();
    }

    private async Task<HttpResponseMessage> Send(Func<Task<HttpResponseMessage>> send)
    {
        var response = await send();
        _bodies.Add(await response.Content.ReadAsStringAsync());
        return response;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    [GeneratedRegex(@"Log\w*\(\s*\w*[Ee]xception\s*,|Log\w*\(\s*(?:ex|e|err)\s*,")]
    private static partial Regex ExceptionAsFirstArgument();

    [GeneratedRegex(@"\{(?:Token|Url|Text|ChatId|Code|Body)(?:[,:][^}]*)?\}", RegexOptions.IgnoreCase)]
    private static partial Regex ContentPlaceholder();

    [GeneratedRegex(@"OwnerNotification|BotPairing|BotIdentity|SendTestNotification|TelegramBot")]
    private static partial Regex SliceFileName();

    [GeneratedRegex(@"\.(?:Application\.(?:Resources|Commands|Queries)|Domain\.Models)\z")]
    private static partial Regex SliceNamespace();

    [GeneratedRegex(@"OwnerNotification|BotPairing|BotIdentity|SendTestNotification")]
    private static partial Regex SliceTypeName();

    private sealed class LeakingSample
    {
        private readonly string _secret = string.Empty;

        public override string ToString() => _secret;
    }
}
