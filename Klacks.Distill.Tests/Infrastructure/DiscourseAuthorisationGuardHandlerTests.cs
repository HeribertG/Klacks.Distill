// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Klacks.Distill.Api.Infrastructure.Network;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The guard of the Discourse authorisation client: exactly the four routes with their methods, no query, POST only with a JSON body
/// of at most 8 KB, HEAD and GET without a body, never a key or client id header, HTTPS on the default port to a normalised host.
/// Every refused request throws before the inner handler sees it.
/// </summary>
[TestFixture]
public class DiscourseAuthorisationGuardHandlerTests
{
    private const string Base = "https://forum.example/";

    private FakeDiscourseHttpHandler _forum = null!;
    private HttpClient _http = null!;

    [SetUp]
    public void SetUp()
    {
        _forum = new FakeDiscourseHttpHandler();
        _http = new HttpClient(new DiscourseAuthorisationGuardHandler { InnerHandler = _forum });
    }

    [TearDown]
    public void TearDown()
    {
        _http.Dispose();
        _forum.Dispose();
    }

    [Test]
    public async Task Each_of_the_four_routes_passes_with_its_method()
    {
        await _http.SendAsync(new HttpRequestMessage(HttpMethod.Head, Base + "user-api-key/new"));
        await _http.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + "site/basic-info.json"));
        await _http.SendAsync(Post("user-api-key/device.json", "{\"a\":1}"));
        await _http.SendAsync(Post("user-api-key/device/poll.json", "{\"device_code\":\"x\"}"));

        _forum.Requests.Select(request => (request.HttpMethod, request.Path)).ShouldBe(
        [
            (HttpMethod.Head, "user-api-key/new"), (HttpMethod.Get, "site/basic-info.json"),
            (HttpMethod.Post, "user-api-key/device.json"), (HttpMethod.Post, "user-api-key/device/poll.json"),
        ]);
    }

    [TestCase("POST", "user-api-key/revoke")]
    [TestCase("POST", "user-api-key")]
    [TestCase("GET", "user-api-key/device.json")]
    [TestCase("GET", "user-api-key/new")]
    [TestCase("HEAD", "site/basic-info.json")]
    [TestCase("POST", "site/basic-info.json")]
    [TestCase("PUT", "user-api-key/device.json")]
    [TestCase("DELETE", "user-api-key/device/poll.json")]
    [TestCase("POST", "user-api-key/device.json?x=1")]
    [TestCase("GET", "site/basic-info.json?x=1")]
    [TestCase("GET", "site/basic-info.json#top")]
    [TestCase("POST", "user-api-key/device/poll")]
    [TestCase("GET", "notifications.json")]
    [TestCase("POST", "/user-api-key//device.json")]
    public async Task Another_path_method_or_query_is_refused(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), Base + path.TrimStart('/'));
        if (method is "POST" or "PUT")
        {
            request.Content = Json("{\"a\":1}");
        }

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() => _http.SendAsync(request));
        _forum.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_post_without_a_json_body_or_over_8_kb_is_refused()
    {
        await Refused(new HttpRequestMessage(HttpMethod.Post, Base + "user-api-key/device.json"));
        await Refused(new HttpRequestMessage(HttpMethod.Post, Base + "user-api-key/device.json")
        {
            Content = new StringContent("device_code=x", Encoding.UTF8, "application/x-www-form-urlencoded"),
        });
        await Refused(Post("user-api-key/device.json", string.Empty));
        await Refused(Post("user-api-key/device.json", "{\"a\":\"" + new string('x', 8200) + "\"}"));
        await Refused(new HttpRequestMessage(HttpMethod.Post, Base + "user-api-key/device.json")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json-patch+json"),
        });

        _forum.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_body_of_exactly_8_kb_passes()
    {
        var body = "{\"a\":\"" + new string('x', 8192 - 8) + "\"}";
        Encoding.UTF8.GetByteCount(body).ShouldBe(8192);

        await _http.SendAsync(Post("user-api-key/device.json", body));

        _forum.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_head_or_get_with_a_body_is_refused()
    {
        await Refused(new HttpRequestMessage(HttpMethod.Head, Base + "user-api-key/new") { Content = Json("{}") });
        await Refused(new HttpRequestMessage(HttpMethod.Get, Base + "site/basic-info.json") { Content = Json("{}") });

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase("User-Api-Key")]
    [TestCase("User-Api-Client-Id")]
    public async Task A_user_api_key_header_is_refused_on_every_route(string header)
    {
        foreach (var request in new[]
        {
            new HttpRequestMessage(HttpMethod.Head, Base + "user-api-key/new"),
            new HttpRequestMessage(HttpMethod.Get, Base + "site/basic-info.json"),
            Post("user-api-key/device.json", "{}"),
            Post("user-api-key/device/poll.json", "{}"),
        })
        {
            request.Headers.Add(header, "0123456789abcdef0123456789abcdef");
            await Refused(request);
        }

        _forum.Requests.ShouldBeEmpty();
    }

    [TestCase("http://forum.example/site/basic-info.json")]
    [TestCase("https://forum.example:8443/site/basic-info.json")]
    [TestCase("https://user:pw@forum.example/site/basic-info.json")]
    [TestCase("https://forum.example./site/basic-info.json")]
    [TestCase("https://localhost/site/basic-info.json")]
    [TestCase("https://10.0.0.1/site/basic-info.json")]
    [TestCase("https://forum.local/site/basic-info.json")]
    public async Task Http_another_port_user_info_or_a_not_normalised_host_is_refused(string address)
    {
        await Refused(new HttpRequestMessage(HttpMethod.Get, address));

        _forum.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_with_its_own_host_header_is_refused()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Base + "site/basic-info.json");
        request.Headers.Host = "evil.example";

        await Refused(request);
    }

    [Test]
    public void A_synchronous_send_is_refused_even_on_an_allowed_route()
    {
        using var invoker = new HttpMessageInvoker(new DiscourseAuthorisationGuardHandler { InnerHandler = _forum }, disposeHandler: false);

        Should.Throw<ReadOnlyRequestRefusedException>(() =>
            invoker.Send(new HttpRequestMessage(HttpMethod.Get, Base + "site/basic-info.json"), CancellationToken.None));
        Should.Throw<ReadOnlyRequestRefusedException>(() => invoker.Send(Post("user-api-key/device.json", "{\"a\":1}"), CancellationToken.None));

        _forum.Requests.ShouldBeEmpty();
    }

    private async Task Refused(HttpRequestMessage request) =>
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(() => _http.SendAsync(request));

    private static HttpRequestMessage Post(string path, string body) =>
        new(HttpMethod.Post, Base + path) { Content = Json(body) };

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
}
