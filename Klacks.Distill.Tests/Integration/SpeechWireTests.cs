// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// What really leaves the process when a sentence is spoken, with the real controller, the real handler and the real client, a speech
/// service on a real loopback port and a recorder in front of every named HTTP client of the host: exactly one request, to the
/// configured loopback address and the speech route; its body holds the prepared text (no markdown, no pseudonym token in any
/// form); no Origin, cookie, referer or guard header is forwarded although the browser sent them; the key goes along as a bearer token
/// only when one is stored. A stored https address on another host is allowed by today's address rule (the rule of the speech input),
/// plain http to another host is not; the test pins that and never lets such a request leave the process.
/// </summary>
[TestFixture]
public class SpeechWireTests
{
    private const string SynthesizePath = "/api/speech/synthesize";
    private const string SettingsPath = "/api/speech/settings";
    private const string ApiKey = "wire-test-key-1f4b";
    private const string OtherHostAddress = "https://stt.example.test/";
    private const string OtherHostPlainAddress = "http://stt.example.test/";
    private const int WavSampleRate = 44100;

    private static readonly byte[] Audio = TestWav.Build(TestWav.PcmFormat, 1, WavSampleRate, 16);
    private static readonly string[] BrowserHeaders = ["Origin", "Cookie", "Referer", "X-Distill-Request", "Sec-Fetch-Site"];

    private readonly ConcurrentQueue<(HttpMethod Method, Uri Uri)> _outbound = [];
    private FakeLoopbackSpeechService _speech = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _speech = await FakeLoopbackSpeechService.StartAsync(Audio);
        _factory = DistillApiFactory.StartOnKestrel(services =>
        {
            services.AddHttpClient(LocalSttContract.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
            services.ConfigureAll<HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(builder =>
                    builder.AdditionalHandlers.Add(new OutboundRecordingHandler(_outbound, LeaveNothingForOtherHosts))));
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        await _speech.DisposeAsync();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _outbound.Clear();
        _speech.Clear();
    }

    [Test]
    public async Task The_only_outbound_request_goes_to_the_configured_loopback_address()
    {
        await ConfigureAsync(_speech.Address);
        _outbound.Clear();

        var response = await SpeakAsync("Guten Tag zusammen.", "de");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Audio);
        var request = _outbound.ToArray().ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri($"http://127.0.0.1:{_speech.Port}/v1/audio/speech"));
        _speech.Received.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_outbound_body_holds_the_prepared_text_and_no_token()
    {
        await ConfigureAsync(_speech.Address);

        await SpeakAsync("**Wichtig:** NAME-0003 und NAME‑0001 schrieben an [MAIL-0002](/x) und tel_0004.", "de");

        var body = _speech.Received.Single().Body;
        using var document = JsonDocument.Parse(body);
        var input = document.RootElement.GetProperty("input").GetString()!;
        input.ShouldBe("Wichtig: unbekannt und unbekannt schrieben an unbekannt und unbekannt.");
        foreach (var forbidden in new[] { "NAME", "MAIL", "TEL", "0003", "0001", "0002", "0004", "**", "[", "](" })
        {
            input.ShouldNotContain(forbidden, Case.Insensitive);
        }
    }

    [Test]
    public async Task No_origin_cookie_or_guard_header_is_forwarded()
    {
        await ConfigureAsync(_speech.Address);
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath)
        {
            Content = new StringContent("{\"text\":\"Hallo Welt.\",\"language\":\"de\"}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Origin", "http://127.0.0.1:5080");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");
        request.Headers.Add("Cookie", "session=browser-cookie-marker");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var received = _speech.Received.Single();
        foreach (var name in BrowserHeaders)
        {
            received.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        received.Authorization.ShouldBeEmpty();
    }

    [Test]
    public async Task The_stored_key_goes_along_as_a_bearer_token_and_only_then()
    {
        await ConfigureAsync(_speech.Address, ApiKey);

        await SpeakAsync("Hallo Welt.", "de");

        _speech.Received.Single().Authorization.ShouldBe($"Bearer {ApiKey}");
    }

    [Test]
    public async Task An_https_address_on_another_host_is_used_only_when_stored_through_the_rule()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", localSttUrl = OtherHostPlainAddress })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        await ConfigureAsync(OtherHostAddress);
        _outbound.Clear();

        var response = await SpeakAsync("Hallo Welt.", "de");

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        var request = _outbound.ToArray().ShouldHaveSingleItem();
        request.Uri.ShouldBe(new Uri(OtherHostAddress + "v1/audio/speech"));
        _speech.Received.ShouldBeEmpty();
    }

    private static HttpResponseMessage? LeaveNothingForOtherHosts(HttpRequestMessage request) =>
        request.RequestUri!.IsLoopback ? null : new HttpResponseMessage(HttpStatusCode.InternalServerError);

    private Task<HttpResponseMessage> SpeakAsync(string text, string language) =>
        _client.PostAsync(SynthesizePath, new StringContent(JsonSerializer.Serialize(new { text, language }), Encoding.UTF8, "application/json"));

    private async Task ConfigureAsync(string address, string? key = null)
    {
        object settings = key is null
            ? new { engine = "LocalStt", localSttUrl = address }
            : new { engine = "LocalStt", localSttUrl = address, apiKey = key };
        (await _client.PutAsJsonAsync(SettingsPath, settings)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
