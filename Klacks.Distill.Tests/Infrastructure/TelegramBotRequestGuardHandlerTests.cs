// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The second layer on the bot client: whoever builds a request through the client, only the fixed host, the three allowed calls
/// with the right method and shape, and a token that passes the token rule reach the network.
/// </summary>
[TestFixture]
public class TelegramBotRequestGuardHandlerTests
{
    private const string Token = "123456789:AAEhBP0av28H-marker0123456789abcdefg";
    private const int OtherPort = 8443;
    private const string OtherHost = "evil.example";

    private int _reached;

    [SetUp]
    public void SetUp() => _reached = 0;

    [Test]
    public async Task A_get_on_the_identity_call_with_a_valid_token_reaches_the_network()
    {
        using var invoker = Invoker();

        using var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe)), CancellationToken.None);

        _reached.ShouldBe(1);
    }

    [TestCase("offset=5&limit=20&timeout=0&allowed_updates=%5B%22message%22%5D")]
    [TestCase("offset=5")]
    [TestCase("")]
    public async Task A_get_on_the_updates_call_with_the_four_allowed_keys_reaches_the_network(string query)
    {
        using var invoker = Invoker();
        var url = Url(TelegramBotApiContract.GetUpdates) + (query.Length == 0 ? string.Empty : "?" + query);

        using var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), CancellationToken.None);

        _reached.ShouldBe(1);
    }

    [Test]
    public async Task A_post_with_a_json_body_on_the_send_call_reaches_the_network()
    {
        using var invoker = Invoker();
        using var request = new HttpRequestMessage(HttpMethod.Post, Url(TelegramBotApiContract.SendMessage)) { Content = JsonContent.Create(new { text = "x" }) };

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        _reached.ShouldBe(1);
    }

    [Test]
    public async Task Another_host_is_refused_before_the_network()
    {
        var url = new UriBuilder(Url(TelegramBotApiContract.GetMe)) { Host = OtherHost }.Uri.ToString();

        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, url));
    }

    [Test]
    public async Task A_plain_http_address_is_refused()
    {
        var url = new UriBuilder(Url(TelegramBotApiContract.GetMe)) { Scheme = Uri.UriSchemeHttp, Port = -1 }.Uri.ToString();

        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, url));
    }

    [Test]
    public async Task Another_port_is_refused()
    {
        var url = new UriBuilder(Url(TelegramBotApiContract.GetMe)) { Port = OtherPort }.Uri.ToString();

        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, url));
    }

    [Test]
    public async Task User_information_in_the_address_is_refused()
    {
        var url = new UriBuilder(Url(TelegramBotApiContract.GetMe)) { UserName = "u", Password = "p" }.Uri.ToString();

        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, url));
    }

    [Test]
    public async Task A_fragment_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe) + "#x"));
    }

    [Test]
    public async Task A_host_header_of_its_own_is_refused()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe));
        request.Headers.Host = OtherHost;

        await ShouldRefuseAsync(request);
    }

    [TestCase("deleteWebhook")]
    [TestCase("setWebhook")]
    [TestCase("sendPhoto")]
    [TestCase("forwardMessage")]
    [TestCase("getFile")]
    [TestCase("GETME")]
    [TestCase("")]
    public async Task A_method_outside_the_three_is_refused(string method)
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(method)));
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Post, Url(method)) { Content = JsonContent.Create(new { }) });
    }

    [Test]
    public async Task A_post_to_the_identity_call_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Post, Url(TelegramBotApiContract.GetMe)) { Content = JsonContent.Create(new { }) });
    }

    [Test]
    public async Task A_get_with_a_body_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe)) { Content = JsonContent.Create(new { }) });
    }

    [Test]
    public async Task The_send_call_as_a_get_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.SendMessage)));
    }

    [Test]
    public async Task The_send_call_without_a_body_or_with_a_query_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Post, Url(TelegramBotApiContract.SendMessage)));
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Post, Url(TelegramBotApiContract.SendMessage) + "?offset=1")
        {
            Content = JsonContent.Create(new { }),
        });
    }

    [Test]
    public async Task An_extra_path_segment_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe) + "/extra"));
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe) + "/"));
    }

    [TestCase("url=https%3A%2F%2Fevil.example")]
    [TestCase("offset=1&offset=2")]
    [TestCase("offset=1&chat_id=5")]
    [TestCase("allowed_updates=a&Allowed_Updates=b")]
    public async Task A_query_key_that_is_not_allowed_or_is_repeated_is_refused(string query)
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetUpdates) + "?" + query));
    }

    [Test]
    public async Task A_query_on_the_identity_call_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe) + "?offset=1"));
    }

    [TestCase("12345:a/b" + "cdefghijklmnopqrstuvwxyzABCDEFGH")]
    [TestCase("12345:ab" + "cdefghijklmnopqrstuvwxyzABCD..")]
    [TestCase("12345:short")]
    [TestCase("not-a-token")]
    [TestCase("")]
    public async Task A_token_that_fails_the_token_rule_is_refused(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, TelegramBotApiContract.BaseUrl + token + "/" + TelegramBotApiContract.GetMe);

        await ShouldRefuseAsync(request);
    }

    [Test]
    public async Task A_path_that_does_not_start_with_the_bot_segment_is_refused()
    {
        var uri = TelegramBotApiContract.BaseUri;
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, $"{uri.Scheme}://{uri.Host}/{Token}/{TelegramBotApiContract.GetMe}"));
    }

    [Test]
    public async Task A_relative_address_is_refused()
    {
        await ShouldRefuseAsync(new HttpRequestMessage(HttpMethod.Get, new Uri("/x", UriKind.Relative)));
    }

    [Test]
    public void The_refusal_message_names_nothing_of_the_request()
    {
        new TelegramBotRequestRefusedException().Message.ShouldNotContain(Token);
        new TelegramBotRequestRefusedException().Message.ShouldNotContain(TelegramBotApiContract.BaseUri.Host);
    }

    [Test]
    public void A_synchronous_send_is_refused_even_on_an_allowed_call()
    {
        using var invoker = Invoker();
        using var identity = new HttpRequestMessage(HttpMethod.Get, Url(TelegramBotApiContract.GetMe));
        using var send = new HttpRequestMessage(HttpMethod.Post, Url(TelegramBotApiContract.SendMessage)) { Content = JsonContent.Create(new { text = "x" }) };

        Should.Throw<TelegramBotRequestRefusedException>(() => invoker.Send(identity, CancellationToken.None));
        Should.Throw<TelegramBotRequestRefusedException>(() => invoker.Send(send, CancellationToken.None));

        _reached.ShouldBe(0);
    }

    private static string Url(string method) => TelegramBotApiContract.BaseUrl + Token + "/" + method;

    private async Task ShouldRefuseAsync(HttpRequestMessage request)
    {
        using var invoker = Invoker();
        using var _ = request;

        await Should.ThrowAsync<TelegramBotRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));

        _reached.ShouldBe(0);
    }

    private HttpMessageInvoker Invoker()
    {
        var network = new FuncHttpMessageHandler((_, _) =>
        {
            _reached++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        return new HttpMessageInvoker(new TelegramBotRequestGuardHandler { InnerHandler = network }, disposeHandler: false);
    }
}
