// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The strict Misskey server must itself detect what it is there to catch: each shape outside the six allowed requests is refused,
/// recorded as a violation and never answered, and the allowed shapes pass. Without this, a silent server could let an integration test
/// pass although the application had sent something it must never send.
/// </summary>
[TestFixture]
public class MisskeyStrictServerTests
{
    private const string Host = StrictMisskeyServer.DefaultHost;
    private const string Session = "6f1c2b0e-9d3a-4f7e-8a5b-1c2d3e4f5a6b";
    private const string ValidList = "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}";

    private StrictMisskeyServer _server = null!;
    private HttpClient _client = null!;

    public static IEnumerable<TestCaseData> Refused()
    {
        yield return Case("mark as read true", Read("api/i/notifications", "{\"limit\":50,\"markAsRead\":true,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}"));
        yield return Case("mark as read missing", Read("api/i/notifications", "{\"limit\":50,\"includeTypes\":[\"mention\",\"reply\",\"quote\"]}"));
        yield return Case("key i", Read("api/i/notifications", "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"i\":\"x\"}"));
        yield return Case("token in body", Read("api/i/notifications", "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"sinceId\":\"" + FakeMisskeyHost.DefaultToken + "\"}"));
        yield return Case("foreign type", Read("api/i/notifications", "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reaction\"]}"));
        yield return Case("foreign key", Read("api/i/notifications", "{\"limit\":50,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"extraKey\":[]}"));
        yield return Case("chat room", Read("api/chat/history", "{\"limit\":20,\"room\":true}"));
        yield return Case("chat without room", Read("api/chat/history", "{\"limit\":20}"));
        yield return Case("note with extra key", Read("api/notes/show", "{\"noteId\":\"9n00000001\",\"x\":1}"));
        yield return Case("wrong token", Read("api/i/notifications", ValidList, token: "ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ"));
        yield return Case("no token", Read("api/i/notifications", ValidList, token: null));
        yield return Case("authorization on meta", Meta(token: FakeMisskeyHost.DefaultToken));
        yield return Case("authorization on check", Check(token: FakeMisskeyHost.DefaultToken));
        yield return Case("body on check", Check(body: "{}"));
        yield return Case("meta with detail true", Meta(body: "{\"detail\":true}"));
        yield return Case("get method", () => new HttpRequestMessage(HttpMethod.Get, $"https://{Host}/api/meta"));
        yield return Case("unknown host", () => Meta(host: "elsewhere.example")());
        yield return Case("unknown path", Read("api/unknown", "{}"));
        yield return Case("query", Read("api/i/notifications?x=1", ValidList));
        yield return Case("http scheme", () => new HttpRequestMessage(HttpMethod.Post, $"http://{Host}/api/meta"));
    }

    [SetUp]
    public void SetUp()
    {
        _server = new StrictMisskeyServer();
        _client = new HttpClient(_server, disposeHandler: false);
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _server.Close();
    }

    [TestCaseSource(nameof(Refused))]
    public async Task A_shape_outside_the_six_routes_is_refused_recorded_and_never_answered(Func<HttpRequestMessage> build)
    {
        using var request = build();

        await Should.ThrowAsync<InvalidOperationException>(() => _client.SendAsync(request));

        _server.Violations.Count.ShouldBe(1);
        _server.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_six_allowed_shapes_pass()
    {
        foreach (var build in new[]
        {
            Meta(body: "{\"detail\":false}"),
            Check(),
            Read("api/i/notifications", ValidList),
            Read("api/i/notifications", "{\"limit\":1,\"markAsRead\":false,\"includeTypes\":[\"mention\",\"reply\",\"quote\"],\"sinceId\":\"9a00000001\",\"untilId\":\"9a00000009\"}"),
            Read("api/chat/history", "{\"limit\":20,\"room\":false}"),
            Read("api/notes/show", "{\"noteId\":\"9n00000001\"}"),
            Read("api/chat/messages/show", "{\"messageId\":\"9c00000001\"}"),
        })
        {
            using var request = build();
            using var response = await _client.SendAsync(request);
            response.ShouldNotBeNull();
        }

        _server.Violations.ShouldBeEmpty();
        _server.Requests.Count.ShouldBe(7);
    }

    private static TestCaseData Case(string name, Func<HttpRequestMessage> build) => new TestCaseData(build) { TestName = "Refused_" + name.Replace(' ', '_') };

    private static Func<HttpRequestMessage> Meta(string host = Host, string? token = null, string body = "{\"detail\":false}") => () =>
        Post($"https://{host}/api/meta", body, token);

    private static Func<HttpRequestMessage> Check(string? token = null, string? body = null) => () =>
        Post($"https://{Host}/api/miauth/{Session}/check", body, token);

    private static Func<HttpRequestMessage> Read(string path, string body, string? token = FakeMisskeyHost.DefaultToken) => () =>
        Post($"https://{Host}/{path}", body, token);

    private static HttpRequestMessage Post(string uri, string? body, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.UserAgent.ParseAdd(StrictMisskeyServer.UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(StrictMisskeyServer.BearerScheme, token);
        }

        return request;
    }
}
