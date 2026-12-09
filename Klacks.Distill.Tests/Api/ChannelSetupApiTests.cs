// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The routes of the channel setup guide on the real application: session, request guard and cross-site refusal; the overview with
/// every kind of the catalogue and the services that come by mail; the one self-opening after a default model; the refusal of unknown,
/// numbered, empty and unavailable kinds; choose, skip and postpone as the overview shows them; skipping a kind that was not chosen;
/// the body limit (on Kestrel, which enforces it).
/// </summary>
[TestFixture]
public class ChannelSetupApiTests
{
    private const string OverviewPath = "/api/channel-setup";
    private const string AutoOpenPath = "/api/channel-setup/auto-open";
    private const string AutoOpenAtStartPath = "/api/channel-setup/auto-open?atStart=true";
    private const string ChoosePath = "/api/channel-setup/choose";
    private const string SkipPath = "/api/channel-setup/skip/";
    private const string PostponePath = "/api/channel-setup/postpone";
    private const string FinishPath = "/api/channel-setup/finish";
    private const string JsonMediaType = "application/json";
    private const string ProviderId = "groq";
    private const string ModelId = "groq-guide";
    private const int CatalogueSize = 9;

    private readonly Dictionary<HelperNetwork, bool> _helpersAvailable = new();
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _helpersAvailable[HelperNetwork.WhatsApp] = true;
        _helpersAvailable[HelperNetwork.Signal] = true;
        var helpers = Substitute.For<ILinkedDeviceHelpers>();
        helpers.ListHelpersAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<IReadOnlyList<LinkedDeviceHelperInfo>>(
            _helpersAvailable.Select(entry => new LinkedDeviceHelperInfo(
                entry.Key, entry.Value, entry.Value ? null : HelperUnavailableReason.FileMissing, null, null, null, false)).ToList()));
        _factory = DistillApiFactory.StartOnKestrel(services =>
        {
            services.RemoveAll<ILinkedDeviceHelpers>();
            services.AddSingleton(helpers);
            services.RemoveAll<ILlmModelEndpointClient>();
            services.AddSingleton<ILlmModelEndpointClient>(new FakeModelEndpointClient());
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Without_a_session_the_overview_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.GetAsync(OverviewPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _client.GetAsync(OverviewPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Without_a_session_every_write_is_401_and_changes_nothing()
    {
        await SeedDefaultModelAsync();
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.PostAsync(AutoOpenPath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadAsync(await _client.PostAsync(AutoOpenPath, null))).GetProperty("claimed").GetBoolean().ShouldBeTrue();

        (await _client.PostAsync(ChoosePath, Json("{\"kinds\":[\"Telegram\"]}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var before = (await OverviewAsync()).GetRawText();

        (await anonymous.PostAsync(ChoosePath, Json("{\"kinds\":[\"Mastodon\"]}"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync(SkipPath + "Telegram", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync(FinishPath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await OverviewAsync()).GetRawText().ShouldBe(before);
    }

    [Test]
    public async Task Without_the_request_header_a_write_is_refused_with_403()
    {
        using var client = await _factory.CreateSignedInClientAsync(guarded: false);

        (await client.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OverviewAsync()).GetProperty("state").GetString().ShouldBe("NotStarted");
        (await _client.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_cross_site_write_is_refused()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, FinishPath);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OverviewAsync()).GetProperty("state").GetString().ShouldBe("NotStarted");
        (await _client.PostAsync(FinishPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_overview_lists_every_kind_and_the_known_services()
    {
        var response = await _client.GetAsync(OverviewPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var channels = body.GetProperty("channels");
        channels.GetArrayLength().ShouldBe(CatalogueSize);
        channels[0].GetProperty("kind").GetString().ShouldBe("Imap");
        body.GetProperty("mailRouteServices").EnumerateArray().Select(name => name.GetString()).ShouldContain("Instagram");
        body.GetProperty("state").GetString().ShouldBe("NotStarted");
    }

    [Test]
    public async Task The_auto_open_is_claimed_once_after_a_default_model()
    {
        (await ReadAsync(await _client.PostAsync(AutoOpenPath, null))).GetProperty("claimed").GetBoolean().ShouldBeFalse();
        await SeedDefaultModelAsync();

        var first = await ReadAsync(await _client.PostAsync(AutoOpenPath, null));
        var second = await ReadAsync(await _client.PostAsync(AutoOpenPath, null));

        first.GetProperty("claimed").GetBoolean().ShouldBeTrue();
        first.GetProperty("overview").GetProperty("channels").GetArrayLength().ShouldBe(CatalogueSize);
        second.GetProperty("claimed").GetBoolean().ShouldBeFalse();
        second.GetProperty("overview").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_postponed_self_opened_guide_comes_back_once_at_the_next_start_and_never_when_leaving_the_settings()
    {
        await SeedDefaultModelAsync();
        (await ReadAsync(await _client.PostAsync(AutoOpenPath, null))).GetProperty("claimed").GetBoolean().ShouldBeTrue();
        (await _client.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var leaving = await ReadAsync(await _client.PostAsync(AutoOpenPath, null));
        var start = await ReadAsync(await _client.PostAsync(AutoOpenAtStartPath, null));
        (await _client.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var nextStart = await ReadAsync(await _client.PostAsync(AutoOpenAtStartPath, null));

        leaving.GetProperty("claimed").GetBoolean().ShouldBeFalse();
        start.GetProperty("claimed").GetBoolean().ShouldBeTrue();
        start.GetProperty("overview").GetProperty("state").GetString().ShouldBe("Choosing");
        nextStart.GetProperty("claimed").GetBoolean().ShouldBeFalse();
    }

    [TestCase("{\"kinds\":[\"Fax\"]}", "Kinds")]
    [TestCase("{\"kinds\":[99]}", "$.kinds[0]")]
    [TestCase("{\"kinds\":[2]}", "$.kinds[0]")]
    [TestCase("{\"kinds\":[\"2\"]}", "Kinds")]
    [TestCase("{\"kinds\":[\"imap\"]}", "Kinds")]
    [TestCase("{\"kinds\":[\" Imap\"]}", "Kinds")]
    [TestCase("{\"kinds\":[null]}", "Kinds")]
    [TestCase("{\"kinds\":[]}", "Kinds")]
    [TestCase("{\"kinds\":[\"Imap\",\"Imap\"]}", "Kinds")]
    [TestCase("{\"kinds\":null}", "Kinds")]
    [TestCase("{}", "Kinds")]
    public async Task An_unknown_kind_is_a_400(string body, string key)
    {
        var response = await _client.PostAsync(ChoosePath, Json(body));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name).ShouldContain(key);
        (await OverviewAsync()).GetProperty("state").GetString().ShouldBe("NotStarted");
    }

    [TestCase("Fax")]
    [TestCase("7")]
    [TestCase("Imap,Slack")]
    [TestCase("imap")]
    [TestCase("+7")]
    [TestCase(" Imap")]
    public async Task Skipping_an_unknown_kind_is_a_400(string kind)
    {
        var response = await _client.PostAsync(SkipPath + Uri.EscapeDataString(kind), null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name).ShouldBe(["kind"]);
    }

    [Test]
    public async Task Choose_then_skip_then_postpone_shows_in_the_overview()
    {
        (await _client.PostAsync(ChoosePath, Json("{\"kinds\":[\"Telegram\",\"Mastodon\"]}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsync(SkipPath + "Mastodon", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsync(PostponePath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var body = await OverviewAsync();

        body.GetProperty("state").GetString().ShouldBe("Postponed");
        body.GetProperty("open").EnumerateArray().Select(kind => kind.GetString()).ShouldBe(["Telegram"]);
        Channel(body, "Mastodon").GetProperty("skipped").GetBoolean().ShouldBeTrue();
        Channel(body, "Telegram").GetProperty("chosen").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Skipping_a_kind_that_was_not_chosen_is_409()
    {
        (await _client.PostAsync(SkipPath + "Slack", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Choosing_an_unavailable_kind_is_400()
    {
        _helpersAvailable[HelperNetwork.WhatsApp] = false;

        var response = await _client.PostAsync(ChoosePath, Json("{\"kinds\":[\"WhatsApp\"]}"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name).ShouldBe(["Kinds"]);
        (await OverviewAsync()).GetProperty("state").GetString().ShouldBe("NotStarted");
        (await _client.PostAsync(ChoosePath, Json("{\"kinds\":[\"Signal\"]}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_body_over_the_limit_is_413()
    {
        var body = $"{{\"kinds\":[\"Imap\"],\"x\":\"{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        (await _client.PostAsync(ChoosePath, Json(body))).StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await OverviewAsync()).GetProperty("state").GetString().ShouldBe("NotStarted");
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, JsonMediaType);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static JsonElement Channel(JsonElement overview, string kind) =>
        overview.GetProperty("channels").EnumerateArray().Single(entry => entry.GetProperty("kind").GetString() == kind);

    private async Task<JsonElement> OverviewAsync() => await ReadAsync(await _client.GetAsync(OverviewPath));

    private async Task SeedDefaultModelAsync()
    {
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "Groq", apiKey = "gsk-channel-guide-test-key", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1/", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsJsonAsync("/api/llm/models", new { modelId = ModelId, modelName = "Guide", apiModelId = "guide", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync($"/api/llm/models/{ModelId}/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
