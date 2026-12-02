// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The owner's bot client on a stub network, never the real service: the fixed address and body of a send, the mapping of every
/// answer to an outcome, the bounded answers, and the pairing read that keeps nothing but a chat number and a time.
/// </summary>
[TestFixture]
public class TelegramBotNotificationChannelTests
{
    private const string Token = "123456789:AAEhBP0av28H-marker0123456789abcdefg";
    private const string Marker = "leak-marker-5c1e";
    private const long ChatId = 4711004711;
    private const string Code = "pairing-code_0123456789";
    private const long StartedUnix = 1_800_000_000;
    private const int RetryAfter = 42;

    private static readonly DateTime NotBefore = DateTimeOffset.FromUnixTimeSeconds(StartedUnix).UtcDateTime;

    private LogCapture _logs = null!;
    private FuncHttpMessageHandler _network = null!;
    private List<string> _bodies = null!;
    private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond = null!;
    private OwnerNotificationSetting _setting = null!;
    private ISecretProtector _protector = null!;
    private ServiceProvider _provider = null!;

    [SetUp]
    public void SetUp()
    {
        _logs = new LogCapture();
        _bodies = [];
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":true,"result":{"message_id":7}}"""));
        _setting = new OwnerNotificationSetting
        {
            Id = 1, TelegramEnabled = true, ProtectedBotToken = "protected-blob", ChatId = ChatId, ChannelState = OwnerNotificationChannelState.Ready,
        };
        _protector = Substitute.For<ISecretProtector>();
        _protector.Unprotect(Arg.Any<string>()).Returns(Token);
        _network = new FuncHttpMessageHandler(async (request, cancellationToken) =>
        {
            _bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return await _respond(request, cancellationToken);
        });
        var services = new ServiceCollection();
        services.AddTelegramBotHttpClient();
        services.AddHttpClient(TelegramBotApiContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _network);
        _provider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        _network.Dispose();
    }

    [Test]
    public async Task The_send_goes_to_the_fixed_host_and_path_with_the_stored_chat_id_and_no_parse_mode()
    {
        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        var request = _network.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri!.ToString().ShouldBe(TelegramBotApiContract.BaseUrl + Token + "/" + TelegramBotApiContract.SendMessage);
        request.RequestUri.Query.ShouldBeEmpty();
        using var body = JsonDocument.Parse(_bodies.Single());
        var names = body.RootElement.EnumerateObject().Select(property => property.Name).ToList();
        names.ShouldBe(["chat_id", "text", "link_preview_options"], ignoreOrder: true);
        body.RootElement.GetProperty("chat_id").GetInt64().ShouldBe(ChatId);
        body.RootElement.GetProperty("text").GetString().ShouldBe(Text().Value);
    }

    [Test]
    public async Task Link_previews_are_switched_off()
    {
        await Channel().DeliverAsync(Text(), CancellationToken.None);

        using var body = JsonDocument.Parse(_bodies.Single());
        body.RootElement.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean().ShouldBeTrue();
    }

    [TestCase(OwnerNotificationChannelState.NotConfigured)]
    [TestCase(OwnerNotificationChannelState.TokenRejected)]
    [TestCase(OwnerNotificationChannelState.RecipientUnreachable)]
    public async Task Without_ready_state_nothing_is_sent(OwnerNotificationChannelState state)
    {
        _setting.ChannelState = state;

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_token_or_a_chat_nothing_is_sent()
    {
        _setting.ProtectedBotToken = null;
        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);

        _setting.ProtectedBotToken = "protected-blob";
        _setting.ChatId = null;
        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_token_that_fails_the_token_rule_is_refused_without_a_request()
    {
        _protector.Unprotect(Arg.Any<string>()).Returns("12345:short");

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_stored_token_that_cannot_be_decrypted_is_a_rejected_token_without_a_request()
    {
        _protector.Unprotect(Arg.Any<string>()).Returns(_ => throw new CryptographicException());

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.TokenRejected);
        _network.Requests.ShouldBeEmpty();
    }

    [TestCase(HttpStatusCode.Unauthorized, OwnerNotificationDeliveryOutcome.TokenRejected)]
    [TestCase(HttpStatusCode.NotFound, OwnerNotificationDeliveryOutcome.TokenRejected)]
    [TestCase(HttpStatusCode.Forbidden, OwnerNotificationDeliveryOutcome.RecipientUnreachable)]
    [TestCase(HttpStatusCode.BadRequest, OwnerNotificationDeliveryOutcome.RecipientUnreachable)]
    [TestCase(HttpStatusCode.TooManyRequests, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.InternalServerError, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.BadGateway, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.ServiceUnavailable, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.Conflict, OwnerNotificationDeliveryOutcome.Refused)]
    [TestCase(HttpStatusCode.RequestEntityTooLarge, OwnerNotificationDeliveryOutcome.Refused)]
    [TestCase(HttpStatusCode.Redirect, OwnerNotificationDeliveryOutcome.Refused)]
    [TestCase(HttpStatusCode.MovedPermanently, OwnerNotificationDeliveryOutcome.Refused)]
    public async Task Every_status_maps_to_the_outcome_of_the_table(HttpStatusCode status, OwnerNotificationDeliveryOutcome expected)
    {
        _respond = (_, _) => Task.FromResult(Json(status, """{"ok":false}"""));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(expected);
        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task Too_many_requests_gives_not_sent_with_the_wait_of_the_answer()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.TooManyRequests, $$$"""{"ok":false,"parameters":{"retry_after":{{{RetryAfter}}}}}"""));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        delivery.RetryAfterSeconds.ShouldBe(RetryAfter);
    }

    [TestCase("""{"ok":false,"parameters":{"retry_after":-5}}""")]
    [TestCase("""{"ok":false,"parameters":{"retry_after":"soon"}}""")]
    [TestCase("""{"ok":false,"parameters":{"retry_after":99999999999999}}""")]
    [TestCase("not json")]
    [TestCase("")]
    public async Task An_unusable_wait_is_no_wait_and_no_failure(string body)
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.TooManyRequests, body));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        delivery.RetryAfterSeconds.ShouldBeNull();
    }

    [Test]
    public async Task A_success_status_whose_answer_is_not_ok_is_refused()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":false}"""));
        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);

        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, "not json"));
        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);

        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}"));
        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
    }

    [Test]
    public async Task A_timeout_after_the_request_started_is_ambiguous()
    {
        _respond = (_, _) => throw new TaskCanceledException();

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var cancelled = new CancellationTokenSource();
        _respond = (_, token) =>
        {
            cancelled.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(Json(HttpStatusCode.OK, "{}"));
        };

        await Should.ThrowAsync<OperationCanceledException>(async () => await Channel().DeliverAsync(Text(), cancelled.Token));
    }

    [Test]
    public async Task A_connection_failure_is_not_sent()
    {
        _respond = (_, _) => throw new HttpRequestException();

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task An_answer_over_the_cap_is_refused()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"pad":"{{{padding}}}"}}"""));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
    }

    [Test]
    public async Task A_redirect_is_not_followed_and_not_trusted()
    {
        _respond = (_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://evil.example/");
            return Task.FromResult(response);
        };

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.OK)]
    public async Task The_error_body_is_never_in_the_result_or_the_log(HttpStatusCode status)
    {
        _respond = (_, _) => Task.FromResult(Json(status, $$$"""{"ok":false,"description":"{{{Marker}}}","parameters":{"retry_after":3}}"""));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.ToString().ShouldNotContain(Marker);
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Marker);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(ChatId.ToString());
        _logs.Messages.ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_failed_call_logs_the_outcome_and_the_exception_type_only()
    {
        _respond = (_, _) => throw new HttpRequestException(Marker + Token);

        await Channel().DeliverAsync(Text(), CancellationToken.None);

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldNotContain(Marker);
        logged.ShouldNotContain(Token);
    }

    [Test]
    public async Task The_identity_call_gets_the_bot_name()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":true,"result":{"id":1,"is_bot":true,"first_name":"Distill","username":"my_distill_bot"}}"""));

        var identity = await Channel().CheckTokenAsync(Token, CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        identity.UserName.ShouldBe("my_distill_bot");
        var request = _network.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri!.ToString().ShouldBe(TelegramBotApiContract.BaseUrl + Token + "/" + TelegramBotApiContract.GetMe);
    }

    [TestCase("bad name")]
    [TestCase("ab")]
    [TestCase("a/../b_c_d")]
    public async Task getMe_with_an_odd_user_name_is_refused(string name)
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"id":1,"is_bot":true,"username":"{{{name}}}"}}"""));

        var identity = await Channel().CheckTokenAsync(Token, CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        identity.UserName.ShouldBeNull();
    }

    [Test]
    public async Task The_identity_call_refuses_a_token_that_fails_the_rule_without_a_request()
    {
        var identity = await Channel().CheckTokenAsync("12345:short", CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_identity_call_maps_a_revoked_token_and_a_failure()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.Unauthorized, """{"ok":false}"""));
        (await Channel().CheckTokenAsync(Token, CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.TokenRejected);

        _respond = (_, _) => throw new TaskCanceledException();
        (await Channel().CheckTokenAsync(Token, CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task Only_a_private_start_with_the_exact_code_is_a_candidate()
    {
        var updates = new[]
        {
            Update(10, ChatId, ChatId, isBot: false, "group", Start(Code), StartedUnix + 1),
            Update(11, ChatId, ChatId, isBot: false, "private", Start("wrong-code"), StartedUnix + 1),
            Update(12, ChatId, ChatId, isBot: false, "private", Start(Code) + "x", StartedUnix + 1),
            Update(13, ChatId, ChatId, isBot: false, "private", Start(Code[..^1]), StartedUnix + 1),
            Update(14, ChatId, ChatId, isBot: true, "private", Start(Code), StartedUnix + 1),
            Update(15, ChatId, ChatId + 1, isBot: false, "private", Start(Code), StartedUnix + 1),
            Update(16, ChatId, ChatId, isBot: false, "private", Start(Code), StartedUnix - 1),
            Update(17, ChatId, ChatId, isBot: false, "private", "/start", StartedUnix + 1),
            Update(18, ChatId, ChatId, isBot: false, "private", Code, StartedUnix + 1),
            Update(19, ChatId, ChatId, isBot: false, "private", null, StartedUnix + 1),
        };
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates(updates)));

        var read = await Channel().ReadStartUpdatesAsync(Token, 10, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.Candidate.ShouldBeNull();
        read.NextOffset.ShouldBe(20);
    }

    [Test]
    public async Task A_private_start_with_the_exact_code_is_the_candidate_with_its_chat_and_time()
    {
        var updates = new[]
        {
            Update(30, 99, 99, isBot: false, "group", Start(Code), StartedUnix + 5),
            Update(31, ChatId, ChatId, isBot: false, "private", Start(Code), StartedUnix + 7),
            Update(32, 5, 5, isBot: false, "private", Start(Code), StartedUnix + 9),
        };
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates(updates)));

        var read = await Channel().ReadStartUpdatesAsync(Token, 30, Code, NotBefore, CancellationToken.None);

        read.Candidate.ShouldNotBeNull();
        read.Candidate.ChatId.ShouldBe(ChatId);
        read.Candidate.ReceivedUtc.ShouldBe(NotBefore.AddSeconds(7));
        read.Candidate.ReceivedUtc.Kind.ShouldBe(DateTimeKind.Utc);
        read.NextOffset.ShouldBe(33);
    }

    [Test]
    public async Task The_offset_moves_past_every_seen_update_and_stays_when_there_is_none()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates(Update(7, 1, 1, false, "private", "hello", StartedUnix + 1), Update(9, 1, 1, false, "private", "hello", StartedUnix + 1))));
        (await Channel().ReadStartUpdatesAsync(Token, 3, Code, NotBefore, CancellationToken.None)).NextOffset.ShouldBe(10);

        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates()));
        (await Channel().ReadStartUpdatesAsync(Token, 3, Code, NotBefore, CancellationToken.None)).NextOffset.ShouldBe(3);
    }

    [Test]
    public async Task The_updates_request_has_the_fixed_shape()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates()));

        await Channel().ReadStartUpdatesAsync(Token, 12, Code, NotBefore, CancellationToken.None);

        var request = _network.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Content.ShouldBeNull();
        request.RequestUri!.AbsolutePath.ShouldBe("/bot" + Token + "/" + TelegramBotApiContract.GetUpdates);
        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        query.AllKeys.ShouldBe(["offset", "limit", "timeout", "allowed_updates"], ignoreOrder: true);
        query["offset"].ShouldBe("12");
        query["limit"].ShouldBe(TelegramBotApiContract.UpdatesLimit.ToString());
        query["timeout"].ShouldBe("0");
        query["allowed_updates"].ShouldBe("[\"message\"]");
    }

    [Test]
    public async Task A_failed_updates_read_keeps_the_given_offset_and_names_no_candidate()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.Conflict, """{"ok":false}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, 21, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        read.NextOffset.ShouldBe(21);
        read.Candidate.ShouldBeNull();
    }

    [Test]
    public async Task An_updates_read_with_an_invalid_token_or_code_makes_no_request()
    {
        (await Channel().ReadStartUpdatesAsync("12345:short", 1, Code, NotBefore, CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        (await Channel().ReadStartUpdatesAsync(Token, 1, string.Empty, NotBefore, CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task An_inbound_name_and_text_are_never_logged_or_kept()
    {
        var updates = new[] { Update(40, ChatId, ChatId, isBot: false, "private", "/start " + Code + " " + Marker, StartedUnix + 1) };
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, Updates(updates)));

        var read = await Channel().ReadStartUpdatesAsync(Token, 40, Code, NotBefore, CancellationToken.None);

        read.Candidate.ShouldBeNull();
        string.Join("\n", _logs.AllText).ShouldNotContain(Marker);
        string.Join("\n", _logs.AllText).ShouldNotContain(Code);
        read.ToString().ShouldNotContain(Marker);
    }

    [Test]
    public void The_candidate_keeps_no_name_or_text_and_prints_only_its_type()
    {
        typeof(BotPairingCandidate).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(property => property.Name)
            .ShouldBe([nameof(BotPairingCandidate.ChatId), nameof(BotPairingCandidate.ReceivedUtc)], ignoreOrder: true);
        new BotPairingCandidate(ChatId, NotBefore).ToString().ShouldBe(nameof(BotPairingCandidate));
        typeof(TelegramBotUser).GetProperties().Select(property => property.Name).ShouldNotContain(name => name.Contains("Name", StringComparison.Ordinal));
        typeof(TelegramBotChat).GetProperties().Select(property => property.Name).ShouldNotContain(name => name.Contains("Name", StringComparison.Ordinal));
    }

    [Test]
    public void The_inbound_records_print_no_text()
    {
        var message = new TelegramBotMessage(1, new TelegramBotChat(1, "private"), new TelegramBotUser(1, false), Marker);

        message.ToString().ShouldNotContain(Marker);
        new TelegramBotUpdate(1, message).ToString().ShouldNotContain(Marker);
    }

    private TelegramBotNotificationChannel Channel()
    {
        var settings = Substitute.For<IOwnerNotificationSettingsRepository>();
        settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_setting);
        return new TelegramBotNotificationChannel(
            _provider.GetRequiredService<IHttpClientFactory>(), settings, _protector, new CapturingLogger<TelegramBotNotificationChannel>(_logs));
    }

    private static OwnerNotificationText Text() => OwnerNotificationTemplates.RenderTest("de", null);

    private static string Start(string code) => TelegramBotApiContract.StartCommandPrefix + code;

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private static string Updates(params string[] updates) => $$"""{"ok":true,"result":[{{string.Join(",", updates)}}]}""";

    private static string Update(long updateId, long chatId, long fromId, bool isBot, string chatType, string? text, long date)
    {
        var textPart = text is null ? string.Empty : $$""","text":{{JsonSerializer.Serialize(text)}}""";
        return $$$"""{"update_id":{{{updateId}}},"message":{"message_id":1,"date":{{{date}}},"chat":{"id":{{{chatId}}},"type":"{{{chatType}}}","first_name":"{{{Marker}}}"},"from":{"id":{{{fromId}}},"is_bot":{{{(isBot ? "true" : "false")}}},"first_name":"{{{Marker}}}"}{{{textPart}}}}}""";
    }
}
