// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the client against stub handlers; nothing contacts Microsoft. Every test that gets an answer also checks that no code,
/// token, client id or Microsoft error text reaches the log.
/// </summary>
[TestFixture]
public class MicrosoftTokenClientTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string DeviceCode = "device-code-marker-9a1b";
    private const string UserCode = "USERCODE7";
    private const string VerificationUri = "https://microsoft.com/devicelogin";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string RefreshToken = "refresh-token-marker-4e5f";
    private const string RotatedRefreshToken = "rotated-refresh-marker-6a7b";
    private const string DescriptionMarker = "description-marker-8c9d";
    private const string DeviceCodeEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/devicecode";
    private const string TokenEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/token";
    private const string ImapScopes = "https://outlook.office.com/IMAP.AccessAsUser.All offline_access";
    private const string GraphScopes = "https://graph.microsoft.com/Mail.ReadBasic offline_access";
    private const string DeviceCodeGrant = "urn:ietf:params:oauth:grant-type:device_code";
    private const string RefreshGrant = "refresh_token";
    private const string AnswerWithoutAccessToken = """{"token_type":"Bearer"}""";
    private const string UnreadableAnswer = "<html>Bad gateway </html>";
    private const int ExpiresInSeconds = 900;
    private const int IntervalSeconds = 5;
    private const int AccessTokenLifetimeSeconds = 3600;

    private static readonly string DeviceCodeAnswer =
        $$"""{"device_code":"{{DeviceCode}}","user_code":"{{UserCode}}","verification_uri":"{{VerificationUri}}","expires_in":{{ExpiresInSeconds}},"interval":{{IntervalSeconds}},"message":"To sign in, use a web browser to open the page {{VerificationUri}} and enter the code {{UserCode}} to authenticate."}""";

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public async Task Start_posts_the_client_id_and_the_imap_scope_to_the_device_code_endpoint_and_returns_the_codes()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, DeviceCodeAnswer);

        var start = await CreateClient(handler).StartDeviceCodeAsync(CancellationToken.None);

        start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Started);
        var codes = start.Codes;
        codes.ShouldNotBeNull();
        codes.DeviceCode.ShouldBe(DeviceCode);
        codes.UserCode.ShouldBe(UserCode);
        codes.VerificationUri.ShouldBe(VerificationUri);
        codes.ExpiresInSeconds.ShouldBe(ExpiresInSeconds);
        codes.IntervalSeconds.ShouldBe(IntervalSeconds);
        handler.Methods.ShouldBe([HttpMethod.Post]);
        handler.Uris.Single().AbsoluteUri.ShouldBe(DeviceCodeEndpoint);
        var form = Form(handler.Bodies.Single());
        form.Keys.ShouldBe(["client_id", "scope"], ignoreOrder: true);
        form["client_id"].ShouldBe(ClientId);
        form["scope"].ShouldBe(ImapScopes);
        LogShowsNoSecret();
    }

    [TestCase(0)]
    [TestCase(-3)]
    [TestCase(1)]
    public async Task An_interval_below_the_default_is_raised_to_the_default(int announcedInterval)
    {
        var answer = DeviceCodeAnswer.Replace($"\"interval\":{IntervalSeconds}", $"\"interval\":{announcedInterval}", StringComparison.Ordinal);
        answer.ShouldContain($"\"interval\":{announcedInterval}");

        var codes = (await CreateClient(new RecordingHttpMessageHandler(HttpStatusCode.OK, answer)).StartDeviceCodeAsync(CancellationToken.None)).Codes;

        codes!.IntervalSeconds.ShouldBe(IntervalSeconds);
    }

    [Test]
    public async Task A_longer_interval_than_the_default_is_kept()
    {
        var answer = DeviceCodeAnswer.Replace($"\"interval\":{IntervalSeconds}", "\"interval\":12", StringComparison.Ordinal);

        var codes = (await CreateClient(new RecordingHttpMessageHandler(HttpStatusCode.OK, answer)).StartDeviceCodeAsync(CancellationToken.None)).Codes;

        codes!.IntervalSeconds.ShouldBe(12);
    }

    [TestCase("", MicrosoftSignInOptions.DefaultTenant)]
    [TestCase(ClientId, "evil.example/x")]
    [TestCase(ClientId, "a b")]
    public async Task Without_a_usable_client_id_or_tenant_nothing_is_sent(string clientId, string tenant)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, DeviceCodeAnswer);
        var client = CreateClient(handler, clientId, tenant);

        (await client.StartDeviceCodeAsync(CancellationToken.None)).ShouldSatisfyAllConditions(start => start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable), start => start.Codes.ShouldBeNull());
        (await client.PollDeviceCodeAsync(DeviceCode, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenPollKind.Failed);
        (await client.RefreshAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Failed);
        handler.Uris.ShouldBeEmpty();
    }

    [Test]
    public async Task A_refused_start_gives_null_and_logs_neither_the_answer_nor_a_code()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.BadRequest, ErrorAnswer("invalid_scope"));

        (await CreateClient(handler).StartDeviceCodeAsync(CancellationToken.None)).ShouldSatisfyAllConditions(start => start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable), start => start.Codes.ShouldBeNull());

        LogShowsNoSecret();
    }

    [Test]
    public async Task A_start_answer_whose_page_is_not_https_is_not_used()
    {
        var handler = new RecordingHttpMessageHandler(
            HttpStatusCode.OK, DeviceCodeAnswer.Replace("https://", "http://", StringComparison.Ordinal));

        (await CreateClient(handler).StartDeviceCodeAsync(CancellationToken.None)).ShouldSatisfyAllConditions(start => start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable), start => start.Codes.ShouldBeNull());

        LogShowsNoSecret();
    }

    [TestCase("authorization_pending", MicrosoftTokenPollKind.Pending)]
    [TestCase("slow_down", MicrosoftTokenPollKind.SlowDown)]
    [TestCase("authorization_declined", MicrosoftTokenPollKind.Declined)]
    [TestCase("expired_token", MicrosoftTokenPollKind.Expired)]
    [TestCase("bad_verification_code", MicrosoftTokenPollKind.Failed)]
    [TestCase("invalid_client", MicrosoftTokenPollKind.ClientRejected)]
    [TestCase("unauthorized_client", MicrosoftTokenPollKind.ClientRejected)]
    public async Task A_poll_maps_each_microsoft_error_and_logs_no_code(string error, MicrosoftTokenPollKind expected)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.BadRequest, ErrorAnswer(error));

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(expected);
        result.Tokens.ShouldBeNull();
        handler.Uris.Single().AbsoluteUri.ShouldBe(TokenEndpoint);
        var form = Form(handler.Bodies.Single());
        form.Keys.ShouldBe(["grant_type", "client_id", "device_code"], ignoreOrder: true);
        form["grant_type"].ShouldBe(DeviceCodeGrant);
        form["client_id"].ShouldBe(ClientId);
        form["device_code"].ShouldBe(DeviceCode);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_successful_poll_returns_both_tokens_and_logs_none()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, TokenAnswer(RefreshToken));

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenPollKind.Succeeded);
        result.Tokens!.AccessToken.ShouldBe(AccessToken);
        result.Tokens.RefreshToken.ShouldBe(RefreshToken);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_successful_answer_without_an_access_token_is_a_failure()
    {
        var client = CreateClient(new RecordingHttpMessageHandler(HttpStatusCode.OK, AnswerWithoutAccessToken));

        (await client.PollDeviceCodeAsync(DeviceCode, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenPollKind.Failed);
        (await client.RefreshAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Failed);
        LogShowsNoSecret();
    }

    [Test]
    public async Task An_answer_that_is_not_json_is_a_failure_and_never_reaches_the_log()
    {
        var client = CreateClient(new RecordingHttpMessageHandler(HttpStatusCode.BadRequest, UnreadableAnswer));

        (await client.StartDeviceCodeAsync(CancellationToken.None)).ShouldSatisfyAllConditions(start => start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable), start => start.Codes.ShouldBeNull());
        (await client.PollDeviceCodeAsync(DeviceCode, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        (await client.RefreshAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Failed);

        string.Join("\n", _logs.AllText).ShouldNotContain("Bad gateway");
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_refresh_sends_the_refresh_grant_with_the_scope_and_returns_the_rotated_token()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, TokenAnswer(RotatedRefreshToken));

        var result = await CreateClient(handler).RefreshAsync(RefreshToken, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenRefreshKind.Refreshed);
        result.Tokens!.AccessToken.ShouldBe(AccessToken);
        result.Tokens.RefreshToken.ShouldBe(RotatedRefreshToken);
        result.Tokens.ExpiresInSeconds.ShouldBe(AccessTokenLifetimeSeconds);
        handler.Uris.Single().AbsoluteUri.ShouldBe(TokenEndpoint);
        var form = Form(handler.Bodies.Single());
        form.Keys.ShouldBe(["grant_type", "client_id", "refresh_token", "scope"], ignoreOrder: true);
        form["grant_type"].ShouldBe(RefreshGrant);
        form["client_id"].ShouldBe(ClientId);
        form["refresh_token"].ShouldBe(RefreshToken);
        form["scope"].ShouldBe(ImapScopes);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_refresh_answer_without_a_new_refresh_token_returns_none()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, TokenAnswer(null));

        var result = await CreateClient(handler).RefreshAsync(RefreshToken, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenRefreshKind.Refreshed);
        result.Tokens!.AccessToken.ShouldBe(AccessToken);
        result.Tokens.RefreshToken.ShouldBeNull();
    }

    [TestCase(HttpStatusCode.BadRequest, "invalid_grant", MicrosoftTokenRefreshKind.Rejected)]
    [TestCase(HttpStatusCode.BadRequest, "interaction_required", MicrosoftTokenRefreshKind.Rejected)]
    [TestCase(HttpStatusCode.BadRequest, "invalid_client", MicrosoftTokenRefreshKind.ClientRejected)]
    [TestCase(HttpStatusCode.Unauthorized, "invalid_client", MicrosoftTokenRefreshKind.ClientRejected)]
    [TestCase(HttpStatusCode.BadRequest, "unauthorized_client", MicrosoftTokenRefreshKind.ClientRejected)]
    [TestCase(HttpStatusCode.Unauthorized, "unauthorized_client", MicrosoftTokenRefreshKind.ClientRejected)]
    [TestCase(HttpStatusCode.Unauthorized, "invalid_grant", MicrosoftTokenRefreshKind.Failed)]
    [TestCase(HttpStatusCode.InternalServerError, "server_error", MicrosoftTokenRefreshKind.Failed)]
    [TestCase(HttpStatusCode.Found, "redirect", MicrosoftTokenRefreshKind.Failed)]
    public async Task A_refused_refresh_is_rejected_only_for_a_dead_grant_and_logs_no_token(
        HttpStatusCode statusCode, string error, MicrosoftTokenRefreshKind expected)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer(error));

        var result = await CreateClient(handler).RefreshAsync(RefreshToken, CancellationToken.None);

        result.Kind.ShouldBe(expected);
        result.Tokens.ShouldBeNull();
        LogShowsNoSecret();
    }

    [Test]
    public async Task Start_for_open_links_posts_only_the_graph_scope()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, DeviceCodeAnswer);

        var start = await CreateClient(handler).StartOpenLinkDeviceCodeAsync(CancellationToken.None);

        start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Started);
        handler.Uris.Single().AbsoluteUri.ShouldBe(DeviceCodeEndpoint);
        var form = Form(handler.Bodies.Single());
        form.Keys.ShouldBe(["client_id", "scope"], ignoreOrder: true);
        form["scope"].ShouldBe(GraphScopes);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_graph_refresh_posts_the_refresh_token_with_only_the_graph_scope()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.OK, TokenAnswer(RotatedRefreshToken));

        var result = await CreateClient(handler).RefreshForGraphAsync(RefreshToken, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenRefreshKind.Refreshed);
        result.Tokens!.RefreshToken.ShouldBe(RotatedRefreshToken);
        handler.Uris.Single().AbsoluteUri.ShouldBe(TokenEndpoint);
        var form = Form(handler.Bodies.Single());
        form["grant_type"].ShouldBe(RefreshGrant);
        form["refresh_token"].ShouldBe(RefreshToken);
        form["scope"].ShouldBe(GraphScopes);
        LogShowsNoSecret();
    }

    [TestCase("invalid_grant")]
    [TestCase("interaction_required")]
    [TestCase("consent_required")]
    public async Task A_graph_refresh_microsoft_no_longer_accepts_is_rejected(string error)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.BadRequest, ErrorAnswer(error));

        (await CreateClient(handler).RefreshForGraphAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Rejected);
        LogShowsNoSecret();
    }

    [TestCase(HttpStatusCode.BadRequest, "invalid_client")]
    [TestCase(HttpStatusCode.BadRequest, "unauthorized_client")]
    [TestCase(HttpStatusCode.Unauthorized, "invalid_client")]
    [TestCase(HttpStatusCode.Unauthorized, "unauthorized_client")]
    public async Task A_graph_refresh_whose_application_microsoft_rejects_is_a_client_rejection(HttpStatusCode statusCode, string error)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer(error));

        var result = await CreateClient(handler).RefreshForGraphAsync(RefreshToken, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenRefreshKind.ClientRejected);
        result.Tokens.ShouldBeNull();
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_mailbox_refresh_answered_consent_required_stays_a_failure_as_before()
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.BadRequest, ErrorAnswer("consent_required"));

        (await CreateClient(handler).RefreshAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Failed);
    }

    [Test]
    public async Task A_network_failure_or_a_timeout_is_a_failure_that_logs_only_the_exception_type()
    {
        var network = CreateClient(new ThrowingHttpMessageHandler(new HttpRequestException($"connection refused {DescriptionMarker}")));
        var timeout = CreateClient(new ThrowingHttpMessageHandler(new TaskCanceledException($"timed out {DescriptionMarker}")));

        (await network.StartDeviceCodeAsync(CancellationToken.None)).Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable);
        (await network.PollDeviceCodeAsync(DeviceCode, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        (await timeout.PollDeviceCodeAsync(DeviceCode, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        (await timeout.RefreshAsync(RefreshToken, CancellationToken.None)).Kind.ShouldBe(MicrosoftTokenRefreshKind.Failed);

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldContain(nameof(TaskCanceledException));
        LogShowsNoSecret();
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    public async Task A_poll_answered_with_a_server_status_is_unavailable_and_not_a_final_failure(HttpStatusCode statusCode)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer("server_error"));

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        result.Tokens.ShouldBeNull();
        LogShowsNoSecret();
    }

    [TestCase(HttpStatusCode.Unauthorized, "invalid_client")]
    [TestCase(HttpStatusCode.Unauthorized, "unauthorized_client")]
    public async Task A_poll_whose_application_microsoft_rejects_with_401_is_a_final_client_rejection(HttpStatusCode statusCode, string error)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer(error));

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenPollKind.ClientRejected);
        result.Tokens.ShouldBeNull();
        LogShowsNoSecret();
    }

    [TestCase("invalid_request")]
    [TestCase("invalid_grant")]
    public async Task A_poll_answered_401_with_another_error_stays_unavailable(string error)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.Unauthorized, ErrorAnswer(error));

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        LogShowsNoSecret();
    }

    [TestCase("")]
    [TestCase(UnreadableAnswer)]
    public async Task A_poll_answered_401_without_a_readable_body_stays_unavailable(string body)
    {
        var handler = new RecordingHttpMessageHandler(HttpStatusCode.Unauthorized, body);

        var result = await CreateClient(handler).PollDeviceCodeAsync(DeviceCode, CancellationToken.None);

        result.Kind.ShouldBe(MicrosoftTokenPollKind.Unavailable);
        LogShowsNoSecret();
    }

    [TestCase(HttpStatusCode.BadRequest, "invalid_client")]
    [TestCase(HttpStatusCode.BadRequest, "unauthorized_client")]
    [TestCase(HttpStatusCode.Unauthorized, "invalid_client")]
    [TestCase(HttpStatusCode.Unauthorized, "unauthorized_client")]
    public async Task A_start_whose_application_microsoft_rejects_is_a_client_rejection(HttpStatusCode statusCode, string error)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer(error));

        var start = await CreateClient(handler).StartDeviceCodeAsync(CancellationToken.None);

        start.Kind.ShouldBe(MicrosoftDeviceCodeStartKind.ClientRejected);
        start.Codes.ShouldBeNull();
        LogShowsNoSecret();
        string.Join("\n", _logs.AllText).ShouldNotContain(error);
    }

    [TestCase(HttpStatusCode.Unauthorized, "invalid_request")]
    [TestCase(HttpStatusCode.InternalServerError, "invalid_client")]
    [TestCase(HttpStatusCode.TooManyRequests, "invalid_client")]
    public async Task A_start_answered_with_another_error_or_a_server_status_stays_unavailable(HttpStatusCode statusCode, string error)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, ErrorAnswer(error));

        (await CreateClient(handler).StartDeviceCodeAsync(CancellationToken.None)).Kind.ShouldBe(MicrosoftDeviceCodeStartKind.Unavailable);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var client = CreateClient(new RecordingHttpMessageHandler(HttpStatusCode.OK, DeviceCodeAnswer));

        await Should.ThrowAsync<OperationCanceledException>(() => client.StartDeviceCodeAsync(source.Token));
    }

    [Test]
    public void The_types_that_carry_codes_or_tokens_never_show_them_as_text()
    {
        var tokens = new MicrosoftTokens(AccessToken, RefreshToken);
        var texts = new[]
        {
            new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds).ToString(),
            tokens.ToString(),
            MicrosoftTokenPollResult.Succeeded(tokens).ToString(),
            MicrosoftTokenRefreshResult.Refreshed(tokens).ToString(),
        };

        foreach (var text in texts.OfType<string>())
        {
            text.ShouldNotContain(DeviceCode);
            text.ShouldNotContain(AccessToken);
            text.ShouldNotContain(RefreshToken);
        }
    }

    private MicrosoftTokenClient CreateClient(
        HttpMessageHandler handler, string clientId = ClientId, string tenant = MicrosoftSignInOptions.DefaultTenant)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new MicrosoftTokenClient(
            factory,
            Options.Create(new MicrosoftSignInOptions { ClientId = clientId, Tenant = tenant }),
            new CapturingLogger<MicrosoftTokenClient>(_logs));
    }

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { DeviceCode, UserCode, AccessToken, RefreshToken, RotatedRefreshToken, DescriptionMarker, ClientId })
        {
            logged.ShouldNotContain(secret);
        }
    }

    private static Dictionary<string, string> Form(string body) =>
        QueryHelpers.ParseQuery(body).ToDictionary(pair => pair.Key, pair => pair.Value.ToString());

    private static string ErrorAnswer(string error) =>
        $$"""{"error":"{{error}}","error_description":"AADSTS70016: {{DescriptionMarker}} {{DeviceCode}} {{RefreshToken}}","error_codes":[70016]}""";

    private static string TokenAnswer(string? refreshToken) => refreshToken is null
        ? $$"""{"token_type":"Bearer","scope":"{{ImapScopes}}","expires_in":{{AccessTokenLifetimeSeconds}},"access_token":"{{AccessToken}}"}"""
        : $$"""{"token_type":"Bearer","scope":"{{ImapScopes}}","expires_in":{{AccessTokenLifetimeSeconds}},"access_token":"{{AccessToken}}","refresh_token":"{{refreshToken}}"}""";
}
