// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The owner switches one model on or off through <c>PUT /api/llm/models/{modelId}/enabled</c>, without a test call; the default model
/// cannot be switched off, and a model the owner switched is left alone by the model update.
/// </summary>
[TestFixture]
public class LlmModelEnabledApiTests
{
    private const string ModelsPath = "/api/llm/models";
    private const string ProviderId = "groq";
    private const string ModelId = "groq-llama";

    private FakeModelEndpointClient _endpoints = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _endpoints = new FakeModelEndpointClient();
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<ILlmModelEndpointClient>();
            services.AddSingleton<ILlmModelEndpointClient>(_endpoints);
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _endpoints.Lists.Clear();
        _endpoints.TestedModels.Clear();
        _endpoints.ListedProviders.Clear();
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "Groq", apiKey = "gsk-enabled-api-test-key", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1/", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PostAsJsonAsync(ModelsPath, new { modelId = ModelId, modelName = "Llama", apiModelId = "llama", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_model_is_switched_off_and_on_again_without_any_test_call()
    {
        (await PutEnabledAsync(ModelId, false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsEnabledAsync(ModelId)).ShouldBeFalse();

        (await PutEnabledAsync(ModelId, true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsEnabledAsync(ModelId)).ShouldBeTrue();
        _endpoints.TestedModels.ShouldBeEmpty();
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unknown_model_is_not_found()
    {
        (await PutEnabledAsync("groq-unknown", false)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_default_model_cannot_be_switched_off_but_switching_it_on_is_fine()
    {
        (await _client.PutAsync($"{ModelsPath}/{ModelId}/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PutEnabledAsync(ModelId, false)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PutEnabledAsync(ModelId, true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsEnabledAsync(ModelId)).ShouldBeTrue();
    }

    [TestCase("{}")]
    [TestCase("""{"isEnabled":null}""")]
    [TestCase("""{"isEnabled":"yes"}""")]
    [TestCase("{")]
    public async Task A_body_without_a_boolean_is_enabled_is_refused(string body)
    {
        var response = await _client.PutAsync(
            $"{ModelsPath}/{ModelId}/enabled", new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await IsEnabledAsync(ModelId)).ShouldBeTrue();
    }

    [Test]
    public async Task A_missing_is_enabled_is_refused_with_its_key()
    {
        var response = await _client.PutAsync(
            $"{ModelsPath}/{ModelId}/enabled", new StringContent("{}", Encoding.UTF8, MediaTypeNames.Application.Json));

        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldBe(["IsEnabled"]);
    }

    [Test]
    public async Task The_route_needs_the_request_guard_header_and_the_session()
    {
        using var unguarded = _factory.CreateClient();
        await DistillApiFactory.SignInAsync(unguarded);
        using var anonymous = _factory.CreateGuardedClient();

        (await unguarded.PutAsJsonAsync($"{ModelsPath}/{ModelId}/enabled", new { isEnabled = false })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await anonymous.PutAsJsonAsync($"{ModelsPath}/{ModelId}/enabled", new { isEnabled = false })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await IsEnabledAsync(ModelId)).ShouldBeTrue();
    }

    [Test]
    public async Task A_model_the_update_stored_and_the_owner_switched_off_is_left_alone_by_the_next_update()
    {
        (await _client.PostAsJsonAsync(ModelsPath, new { modelId = "groq-chosen", modelName = "Chosen", apiModelId = "chosen", providerId = ProviderId }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.PutAsync($"{ModelsPath}/groq-chosen/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _endpoints.Lists[ProviderId] = FakeModelEndpointClient.Listed("fresh");
        (await _client.PostAsync($"{ModelsPath}/sync", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PutEnabledAsync("groq-fresh", false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _endpoints.TestedModels.Clear();

        (await _client.PostAsync($"{ModelsPath}/sync", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _endpoints.TestedModels.ShouldBeEmpty();
        (await IsEnabledAsync("groq-fresh")).ShouldBeFalse();
    }

    private Task<HttpResponseMessage> PutEnabledAsync(string modelId, bool isEnabled) =>
        _client.PutAsJsonAsync($"{ModelsPath}/{modelId}/enabled", new { isEnabled });

    private async Task<bool> IsEnabledAsync(string modelId) =>
        JsonDocument.Parse(await _client.GetStringAsync(ModelsPath)).RootElement.EnumerateArray()
            .Single(model => model.GetProperty("modelId").GetString() == modelId).GetProperty("isEnabled").GetBoolean();
}
