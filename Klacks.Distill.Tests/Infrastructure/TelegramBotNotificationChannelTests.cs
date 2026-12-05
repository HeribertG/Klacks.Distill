// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

using Klacks.Distill.Tests.Architecture;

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
    private Func<OwnerNotificationSetting> _readSetting = null!;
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
        _readSetting = () => _setting;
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
    [TestCase(HttpStatusCode.BadGateway, OwnerNotificationDeliveryOutcome.Ambiguous)]
    [TestCase(HttpStatusCode.GatewayTimeout, OwnerNotificationDeliveryOutcome.Ambiguous)]
    [TestCase(HttpStatusCode.ServiceUnavailable, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.Created, OwnerNotificationDeliveryOutcome.Ambiguous)]
    [TestCase(HttpStatusCode.Accepted, OwnerNotificationDeliveryOutcome.Ambiguous)]
    [TestCase(HttpStatusCode.NoContent, OwnerNotificationDeliveryOutcome.Ambiguous)]
    [TestCase(HttpStatusCode.PartialContent, OwnerNotificationDeliveryOutcome.Ambiguous)]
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

    [TestCase(HttpStatusCode.BadGateway, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.GatewayTimeout, OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(HttpStatusCode.Created, OwnerNotificationDeliveryOutcome.Refused)]
    [TestCase(HttpStatusCode.NoContent, OwnerNotificationDeliveryOutcome.Refused)]
    public async Task A_read_call_keeps_the_plain_mapping_for_gateway_errors_and_other_success_statuses(
        HttpStatusCode status, OwnerNotificationDeliveryOutcome expected)
    {
        _respond = (_, _) => Task.FromResult(Json(status, """{"ok":true}"""));

        (await Channel().CheckTokenAsync(Token, CancellationToken.None)).Outcome.ShouldBe(expected);
        (await Channel().ReadStartUpdatesAsync(Token, 5, Code, NotBefore, CancellationToken.None)).Outcome.ShouldBe(expected);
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
    public async Task A_success_status_whose_answer_says_not_ok_is_refused()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":false}"""));

        (await Channel().DeliverAsync(Text(), CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
    }

    [TestCase("not json")]
    [TestCase("")]
    [TestCase("{}")]
    [TestCase("[1,2")]
    [TestCase("""{"ok":"yes"}""")]
    public async Task A_success_status_with_an_unreadable_answer_is_ambiguous_because_the_message_may_have_arrived(string body)
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, body));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_timeout_after_the_request_started_is_ambiguous()
    {
        _respond = (_, _) => throw new TaskCanceledException();

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_failing_settings_read_is_not_sent_and_makes_no_request()
    {
        _readSetting = () => throw new InvalidOperationException(Marker);

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        _network.Requests.ShouldBeEmpty();
        string.Join("\n", _logs.AllText).ShouldNotContain(Marker);
    }

    [Test]
    public async Task A_decryption_failure_that_is_no_cryptographic_error_is_not_sent_and_makes_no_request()
    {
        _protector.Unprotect(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException(Marker));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        _network.Requests.ShouldBeEmpty();
        string.Join("\n", _logs.AllText).ShouldNotContain(Marker);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_before_the_hand_over_is_not_sent_and_makes_no_request()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var delivery = await Channel().DeliverAsync(Text(), cancelled.Token);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_while_the_settings_are_read_is_not_sent_and_makes_no_request()
    {
        using var cancelled = new CancellationTokenSource();
        _readSetting = () =>
        {
            cancelled.Cancel();
            throw new OperationCanceledException(cancelled.Token);
        };

        var delivery = await Channel().DeliverAsync(Text(), cancelled.Token);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        _network.Requests.ShouldBeEmpty();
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

    [TestCase(HttpRequestError.NameResolutionError)]
    [TestCase(HttpRequestError.SecureConnectionError)]
    public async Task A_send_that_certainly_never_left_is_not_sent(HttpRequestError error)
    {
        _respond = (_, _) => throw new HttpRequestException(error, null);

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task A_send_refused_by_the_private_network_block_is_not_sent()
    {
        _respond = (_, _) => throw new HttpRequestException(HttpRequestError.Unknown, null, new PrivateNetworkAccessBlockedException("host"));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task A_connection_error_with_a_socket_failure_from_the_connect_step_is_not_sent()
    {
        _respond = (_, _) => throw new HttpRequestException(
            HttpRequestError.ConnectionError, null, new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionRefused));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task A_connection_error_without_a_socket_failure_may_have_left_after_a_send_and_is_ambiguous()
    {
        _respond = (_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, null);

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_connection_error_with_a_broken_stream_is_ambiguous()
    {
        _respond = (_, _) => throw new HttpRequestException(
            HttpRequestError.ConnectionError, null, new IOException("broken", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset)));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [TestCase(HttpRequestError.Unknown)]
    [TestCase(HttpRequestError.ProxyTunnelError)]
    [TestCase(HttpRequestError.ConfigurationLimitExceeded)]
    [TestCase(HttpRequestError.ResponseEnded)]
    [TestCase(HttpRequestError.InvalidResponse)]
    [TestCase(HttpRequestError.HttpProtocolError)]
    [TestCase(HttpRequestError.ExtendedConnectNotSupported)]
    [TestCase(HttpRequestError.UserAuthenticationError)]
    public async Task A_send_that_failed_after_it_may_have_left_is_ambiguous(HttpRequestError error)
    {
        _respond = (_, _) => throw new HttpRequestException(error, null);

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_connection_failure_of_a_read_call_is_not_sent_whatever_the_error()
    {
        _respond = (_, _) => throw new HttpRequestException(HttpRequestError.Unknown, null);

        var identity = await Channel().CheckTokenAsync(Token, CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_body_that_breaks_while_it_is_read_after_a_send_answered_is_ambiguous(bool httpIo)
    {
        _respond = (_, _) => Task.FromResult(Broken(HttpStatusCode.OK, httpIo));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_body_read_that_times_out_after_a_send_answered_is_ambiguous()
    {
        _respond = (_, _) => Task.FromResult(Broken(HttpStatusCode.OK, new OperationCanceledException()));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task A_wait_answer_whose_body_breaks_is_not_sent_without_a_wait()
    {
        _respond = (_, _) => Task.FromResult(Broken(HttpStatusCode.TooManyRequests, httpIo: false));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        delivery.RetryAfterSeconds.ShouldBeNull();
    }

    [Test]
    public async Task A_wait_answer_whose_body_times_out_is_not_sent_without_a_wait()
    {
        _respond = (_, _) => Task.FromResult(Broken(HttpStatusCode.TooManyRequests, new OperationCanceledException()));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        delivery.RetryAfterSeconds.ShouldBeNull();
    }

    [Test]
    public async Task A_read_call_whose_body_breaks_is_not_sent()
    {
        _respond = (_, _) => Task.FromResult(Broken(HttpStatusCode.OK, httpIo: false));

        var identity = await Channel().CheckTokenAsync(Token, CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        (await Channel().ReadStartUpdatesAsync(Token, 5, Code, NotBefore, CancellationToken.None)).Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_while_the_body_is_read_propagates()
    {
        using var cancelled = new CancellationTokenSource();
        _respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new FailingBodyContent(token =>
            {
                cancelled.Cancel();
                token.ThrowIfCancellationRequested();
                return new IOException();
            }),
        });

        await Should.ThrowAsync<OperationCanceledException>(async () => await Channel().DeliverAsync(Text(), cancelled.Token));
    }

    [Test]
    public async Task A_send_answer_over_the_cap_is_ambiguous()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"pad":"{{{padding}}}"}}"""));

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Ambiguous);
    }

    [Test]
    public async Task An_identity_answer_over_the_cap_is_refused()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":{"pad":"{{{padding}}}"}}"""));

        var identity = await Channel().CheckTokenAsync(Token, CancellationToken.None);

        identity.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
    }

    [Test]
    public async Task Without_the_enable_switch_nothing_is_sent()
    {
        _setting.TelegramEnabled = false;

        var delivery = await Channel().DeliverAsync(Text(), CancellationToken.None);

        delivery.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task In_the_internet_mode_the_switch_does_not_stop_a_delivery_but_a_rejected_channel_does()
    {
        _setting.TelegramEnabled = false;

        var delivered = await Channel(DeploymentMode.Internet).DeliverAsync(Text(), CancellationToken.None);
        _setting.ChannelState = OwnerNotificationChannelState.TokenRejected;
        var refused = await Channel(DeploymentMode.Internet).DeliverAsync(Text(), CancellationToken.None);

        delivered.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        refused.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        _network.Requests.Count.ShouldBe(1);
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

    [Test]
    public async Task An_updates_answer_that_is_too_large_is_asked_again_one_update_at_a_time()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxUpdatesResponseBytes);
        var calls = 0;
        _respond = (request, _) => Task.FromResult(Json(
            HttpStatusCode.OK,
            ++calls == 1
                ? $$$"""{"ok":true,"result":[{"update_id":50,"pad":"{{{padding}}}"}]}"""
                : Updates(Update(50, ChatId, ChatId, isBot: false, "private", Start(Code), StartedUnix + 3))));

        var read = await Channel().ReadStartUpdatesAsync(Token, 50, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.Candidate.ShouldNotBeNull();
        read.Candidate.ChatId.ShouldBe(ChatId);
        read.NextOffset.ShouldBe(51);
        _network.Requests.Count.ShouldBe(2);
        Limit(_network.Requests[0]).ShouldBe(TelegramBotApiContract.UpdatesLimit.ToString());
        Limit(_network.Requests[1]).ShouldBe("1");
        Offset(_network.Requests[1]).ShouldBe("50");
    }

    [Test]
    public async Task An_updates_answer_that_cannot_be_read_is_asked_again_one_update_at_a_time()
    {
        var calls = 0;
        _respond = (_, _) => Task.FromResult(Json(
            HttpStatusCode.OK,
            ++calls == 1 ? "<html>proxy</html>" : Updates(Update(8, ChatId, ChatId, isBot: false, "private", Start(Code), StartedUnix + 3))));

        var read = await Channel().ReadStartUpdatesAsync(Token, 8, Code, NotBefore, CancellationToken.None);

        read.Candidate.ShouldNotBeNull();
        read.NextOffset.ShouldBe(9);
        _network.Requests.Count.ShouldBe(2);
        Limit(_network.Requests[1]).ShouldBe("1");
    }

    [Test]
    public async Task A_single_update_that_is_still_too_large_is_skipped_by_one()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxUpdatesResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":[{"update_id":70,"pad":"{{{padding}}}"}]}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, 70, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.Candidate.ShouldBeNull();
        read.NextOffset.ShouldBe(71);
        _network.Requests.Count.ShouldBe(2);
    }

    [TestCase(0L, 987654321L)]
    [TestCase(5L, 987654321L)]
    [TestCase(0L, 1L)]
    public async Task A_single_update_that_is_too_large_is_skipped_by_its_own_number_read_from_the_leading_bytes(long offset, long updateId)
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxUpdatesResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"result":[{"update_id":{{{updateId}}},"pad":"{{{padding}}}"}]}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, offset, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.Candidate.ShouldBeNull();
        read.NextOffset.ShouldBe(Math.Max(offset + 1, updateId + 1));
    }

    [Test]
    public async Task A_too_large_update_whose_number_is_beyond_the_leading_bytes_is_skipped_by_one()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxUpdatesResponseBytes);
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, $$$"""{"ok":true,"pad":"{{{padding}}}","result":[{"update_id":987654321}]}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, 0, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.NextOffset.ShouldBe(1);
    }

    [Test]
    public async Task A_too_large_update_never_reads_more_than_the_leading_bytes_for_its_number()
    {
        var padding = new string('x', (int)TelegramBotApiContract.MaxUpdatesResponseBytes);
        var bytes = Encoding.UTF8.GetBytes($$$"""{"ok":true,"result":[{"update_id":42,"pad":"{{{padding}}}"}]}""");
        var counter = new long[1];
        _respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new CountingBodyContent(bytes, counter) });

        var read = await Channel().ReadStartUpdatesAsync(Token, 0, Code, NotBefore, CancellationToken.None);

        read.NextOffset.ShouldBe(43);
        counter[0].ShouldBeLessThan(TelegramBotApiContract.MaxUpdatesResponseBytes);
    }

    [Test]
    public async Task A_single_update_that_cannot_be_read_is_skipped_by_its_own_number_when_that_is_known()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":true,"result":[{"update_id":90,"message":{"date":"later"}}]}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, 70, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.Candidate.ShouldBeNull();
        read.NextOffset.ShouldBe(91);
    }

    [Test]
    public async Task A_single_update_that_cannot_be_read_and_has_no_number_is_skipped_by_one()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, "not json"));

        var read = await Channel().ReadStartUpdatesAsync(Token, 70, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        read.NextOffset.ShouldBe(71);
        _network.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_failure_of_the_second_updates_read_keeps_the_given_offset()
    {
        var calls = 0;
        _respond = (_, _) => ++calls == 1
            ? Task.FromResult(Json(HttpStatusCode.OK, "not json"))
            : throw new HttpRequestException(HttpRequestError.ConnectionError, null);

        var read = await Channel().ReadStartUpdatesAsync(Token, 70, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.NotSent);
        read.NextOffset.ShouldBe(70);
        read.Candidate.ShouldBeNull();
    }

    [Test]
    public async Task An_updates_answer_that_says_not_ok_is_refused_without_a_second_ask()
    {
        _respond = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"ok":false}"""));

        var read = await Channel().ReadStartUpdatesAsync(Token, 70, Code, NotBefore, CancellationToken.None);

        read.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Refused);
        read.NextOffset.ShouldBe(70);
        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public void The_contract_file_names_each_call_and_the_address_exactly_once_and_only_as_constants()
    {
        var path = RepositoryPaths.ApiSourceFiles().Single(file => file.EndsWith("TelegramBotApiContract.cs", StringComparison.Ordinal));
        var source = File.ReadAllText(path);

        foreach (var literal in new[] { TelegramBotApiContract.GetMe, TelegramBotApiContract.GetUpdates, TelegramBotApiContract.SendMessage, TelegramBotApiContract.BaseUrl })
        {
            CountOf(source, literal).ShouldBe(1, literal);
        }

        var header = source[..source.IndexOf("public static class", StringComparison.Ordinal)];
        header.ShouldNotContain("api.telegram");
        header.ShouldNotContain(TelegramBotApiContract.GetMe);
        header.ShouldNotContain(TelegramBotApiContract.GetUpdates);
        header.ShouldNotContain(TelegramBotApiContract.SendMessage);
    }

    private static int CountOf(string source, string literal)
    {
        var count = 0;
        for (var index = source.IndexOf(literal, StringComparison.Ordinal); index >= 0; index = source.IndexOf(literal, index + literal.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static string? Limit(HttpRequestMessage request) => System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["limit"];

    private static string? Offset(HttpRequestMessage request) => System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["offset"];

    private TelegramBotNotificationChannel Channel(DeploymentMode mode = DeploymentMode.Local)
    {
        var settings = Substitute.For<IOwnerNotificationSettingsRepository>();
        settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_readSetting()));
        return new TelegramBotNotificationChannel(
            _provider.GetRequiredService<IHttpClientFactory>(),
            settings,
            _protector,
            Options.Create(new DeploymentOptions { Mode = mode }),
            new CapturingLogger<TelegramBotNotificationChannel>(_logs));
    }

    private static OwnerNotificationText Text() => OwnerNotificationTemplates.RenderTest("de", null);

    private static HttpResponseMessage Broken(HttpStatusCode status, bool httpIo) =>
        Broken(status, httpIo ? new HttpIOException(HttpRequestError.ResponseEnded) : new IOException());

    private static HttpResponseMessage Broken(HttpStatusCode status, Exception failure) =>
        new(status) { Content = new FailingBodyContent(_ => failure) };

    private sealed class CountingBodyContent(byte[] bytes, long[] counter) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return true;
        }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
            Task.FromResult<Stream>(new CountingStream(new MemoryStream(bytes), count => Interlocked.Add(ref counter[0], count)));

        private sealed class CountingStream(Stream inner, Func<int, long> counted) : Stream
        {
            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                var read = await inner.ReadAsync(buffer, cancellationToken);
                counted(read);
                return read;
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }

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
