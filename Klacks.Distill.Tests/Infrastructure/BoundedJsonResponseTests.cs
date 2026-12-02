// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Network;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The shared bounded JSON transport of the web-source clients: every limit comes from the client's options, nothing leaves the
/// process (the answers come from a fake handler).
/// </summary>
[TestFixture]
public class BoundedJsonResponseTests
{
    private const string Address = "https://api.example/v0/item/1.json";
    private const string RemainingHeader = "X-RateLimit-Remaining";
    private const int SmallCap = 100;
    private const int ShallowDepth = 2;
    private const int ReadChunk = 7;
    private const string ErrorTypeProperty = "error_type";

    private static readonly NetworkClientOptions Defaults = new(30, 2L * 1024 * 1024, 16, "Klacks.Distill", RemainingHeader);

    [Test]
    public async Task The_body_cap_comes_from_the_options_not_a_constant()
    {
        var options = Defaults with { MaxResponseBytes = SmallCap };
        var fits = "\"" + new string('a', SmallCap - 2) + "\"";
        var tooLong = "\"" + new string('a', SmallCap - 1) + "\"";

        using var ok = await SendAsync(Json(fits), options);
        using var tooLarge = await SendAsync(Json(tooLong), options);
        using var tooLargeUndeclared = await SendAsync(UndeclaredLength(tooLong), options);

        ok.Kind.ShouldBe(NetworkCallKind.Ok);
        tooLarge.Kind.ShouldBe(NetworkCallKind.TooLarge);
        tooLargeUndeclared.Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task The_depth_cap_comes_from_the_options()
    {
        using var shallow = await SendAsync(Json("[[1]]"), Defaults with { MaxJsonDepth = ShallowDepth });
        using var deep = await SendAsync(Json("[[[1]]]"), Defaults with { MaxJsonDepth = ShallowDepth });
        using var deepWithDefaults = await SendAsync(Json("[[[1]]]"), Defaults);

        shallow.Kind.ShouldBe(NetworkCallKind.Ok);
        deep.Kind.ShouldBe(NetworkCallKind.TooLarge);
        deepWithDefaults.Kind.ShouldBe(NetworkCallKind.Ok);
    }

    [Test]
    public async Task A_missing_remaining_header_option_never_marks_the_limit()
    {
        using var marked = await SendAsync(WithRemaining(Json("{}"), "0"), Defaults);
        using var unmarked = await SendAsync(WithRemaining(Json("{}"), "0"), Defaults with { RateLimitRemainingHeader = null });
        using var notZero = await SendAsync(WithRemaining(Json("{}"), "3"), Defaults);

        marked.LimitReached.ShouldBeTrue();
        unmarked.Kind.ShouldBe(NetworkCallKind.Ok);
        unmarked.LimitReached.ShouldBeFalse();
        notZero.LimitReached.ShouldBeFalse();
    }

    [Test]
    public async Task Not_found_is_gone_only_when_asked()
    {
        using var gone = await SendAsync(Status(HttpStatusCode.NotFound), Defaults, notFoundIsGone: true);
        using var failed = await SendAsync(Status(HttpStatusCode.NotFound), Defaults, notFoundIsGone: false);

        gone.Kind.ShouldBe(NetworkCallKind.Gone);
        failed.Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [TestCase(HttpStatusCode.MovedPermanently)]
    [TestCase(HttpStatusCode.Found)]
    [TestCase(HttpStatusCode.TemporaryRedirect)]
    public async Task A_redirect_is_failed(HttpStatusCode status)
    {
        var response = Status(status);
        response.Headers.Location = new Uri("https://other.example/");

        using var reply = await SendAsync(response, Defaults);

        reply.Kind.ShouldBe(NetworkCallKind.Failed);
        reply.Body.ShouldBeNull();
    }

    [TestCase(17, 17)]
    [TestCase(3600, 3600)]
    [TestCase(1_000_000, 3600)]
    public async Task The_retry_after_of_a_rate_limit_is_clamped_to_the_maximum(int askedSeconds, int expected)
    {
        var response = Status(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(askedSeconds));

        using var reply = await SendAsync(response, Defaults);

        reply.Kind.ShouldBe(NetworkCallKind.RateLimited);
        reply.RetryAfterSeconds.ShouldBe(expected);
        BoundedJsonResponse.MaxRetryAfterSeconds.ShouldBe(3600);
    }

    [Test]
    public async Task A_json_null_body_is_ok_with_a_null_root()
    {
        using var reply = await SendAsync(Json("null"), Defaults);

        reply.Kind.ShouldBe(NetworkCallKind.Ok);
        reply.Body.ShouldNotBeNull();
        reply.Body.RootElement.ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task The_transport_adds_no_header_of_its_own_the_client_defaults_are_the_one_source()
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(Json("{}")));
        using var bare = new HttpClient(handler);
        using var configured = new HttpClient(handler);
        NetworkHttpClientSetup.ApplyDefaultHeaders(configured, Defaults with { UserAgent = "Agent.Name" });

        using (var request = new HttpRequestMessage(HttpMethod.Get, Address))
        using (await BoundedJsonResponse.SendAsync(bare, request, false, Defaults, CancellationToken.None))
        {
        }

        using (var request = new HttpRequestMessage(HttpMethod.Get, Address))
        using (await BoundedJsonResponse.SendAsync(configured, request, false, Defaults, CancellationToken.None))
        {
        }

        handler.Requests[0].Headers.UserAgent.ShouldBeEmpty();
        handler.Requests[0].Headers.Accept.ShouldBeEmpty();
        handler.Requests[1].Headers.UserAgent.ToString().ShouldBe("Agent.Name");
        handler.Requests[1].Headers.Accept.ToString().ShouldBe(MediaTypeNames.Application.Json);
    }

    [Test]
    public async Task A_failure_of_the_network_is_a_failed_reply_that_names_only_the_exception_type()
    {
        var handler = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("secret-marker"));
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);

        using var reply = await BoundedJsonResponse.SendAsync(client, request, false, Defaults, CancellationToken.None);

        reply.Kind.ShouldBe(NetworkCallKind.Failed);
        reply.ExceptionType.ShouldBe(nameof(HttpRequestException));
    }

    [Test]
    public async Task A_non_json_answer_is_failed()
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html></html>", Encoding.UTF8, "text/html") };

        using var reply = await SendAsync(response, Defaults);

        reply.Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_403_body_error_type_is_kept_when_the_option_names_it()
    {
        using var reply = await SendAsync(
            Forbidden("{\"errors\":[\"x\"],\"error_type\":\"invalid_access\"}"), Defaults with { ForbiddenErrorTypeProperty = ErrorTypeProperty });

        reply.Kind.ShouldBe(NetworkCallKind.Forbidden);
        reply.ErrorType.ShouldBe("invalid_access");
        reply.Body.ShouldBeNull();
    }

    [Test]
    public async Task Without_the_option_a_403_body_is_not_read()
    {
        var stream = new ReadTrackingStream("{\"error_type\":\"invalid_access\"}");
        var content = new StreamContent(stream);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(MediaTypeNames.Application.Json);

        using var reply = await SendAsync(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = content }, Defaults);

        reply.Kind.ShouldBe(NetworkCallKind.Forbidden);
        reply.ErrorType.ShouldBeNull();
        stream.WasRead.ShouldBeFalse();
    }

    [TestCase("\"Invalid Access\"")]
    [TestCase("\"abcdefghijklmnopqrstuvwxyzabcdefghijklmno\"")]
    [TestCase("5")]
    [TestCase("\"\"")]
    [TestCase("null")]
    public async Task An_error_type_of_the_wrong_shape_is_dropped(string value)
    {
        using var reply = await SendAsync(
            Forbidden("{\"error_type\":" + value + "}"), Defaults with { ForbiddenErrorTypeProperty = ErrorTypeProperty });

        reply.Kind.ShouldBe(NetworkCallKind.Forbidden);
        reply.ErrorType.ShouldBeNull();
    }

    [Test]
    public async Task An_error_type_of_exactly_forty_letters_is_kept()
    {
        var forty = new string('a', 40);

        using var reply = await SendAsync(
            Forbidden("{\"error_type\":\"" + forty + "\"}"), Defaults with { ForbiddenErrorTypeProperty = ErrorTypeProperty });

        reply.ErrorType.ShouldBe(forty);
    }

    [Test]
    public async Task A_403_with_a_non_json_or_oversized_body_is_forbidden_without_type()
    {
        var options = Defaults with { ForbiddenErrorTypeProperty = ErrorTypeProperty, MaxResponseBytes = SmallCap };
        var html = new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("<html>error_type invalid_access</html>", Encoding.UTF8, "text/html"),
        };
        var oversized = Forbidden("{\"error_type\":\"invalid_access\",\"pad\":\"" + new string('a', SmallCap) + "\"}");
        var undeclared = UndeclaredLength("{\"error_type\":\"invalid_access\",\"pad\":\"" + new string('a', SmallCap) + "\"}");
        undeclared.StatusCode = HttpStatusCode.Forbidden;
        var broken = Forbidden("{\"error_type\":\"invalid_access\"");
        var array = Forbidden("[\"invalid_access\"]");
        var deep = Forbidden("{\"error_type\":\"invalid_access\",\"x\":[[[[1]]]]}");

        foreach (var response in new[] { html, oversized, undeclared, broken, array, deep })
        {
            using var reply = await SendAsync(response, options with { MaxJsonDepth = ShallowDepth + 1 });

            reply.Kind.ShouldBe(NetworkCallKind.Forbidden);
            reply.ErrorType.ShouldBeNull();
        }
    }

    private static HttpResponseMessage Forbidden(string body) =>
        new(HttpStatusCode.Forbidden) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private static async Task<NetworkReply> SendAsync(HttpResponseMessage response, NetworkClientOptions options, bool notFoundIsGone = false)
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(response));
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);
        return await BoundedJsonResponse.SendAsync(client, request, notFoundIsGone, options, CancellationToken.None);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private static HttpResponseMessage UndeclaredLength(string body)
    {
        var content = new StreamContent(new ChunkedReadStream(body, ReadChunk));
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        content.Headers.ContentLength = null;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage WithRemaining(HttpResponseMessage response, string remaining)
    {
        response.Headers.Add(RemainingHeader, remaining);
        return response;
    }

    private static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    private sealed class ReadTrackingStream(string body) : MemoryStream(Encoding.UTF8.GetBytes(body))
    {
        internal bool WasRead { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            WasRead = true;
            return base.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            WasRead = true;
            return base.Read(buffer);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            WasRead = true;
            return base.ReadAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            WasRead = true;
            return base.ReadAsync(buffer, cancellationToken);
        }
    }
}
