// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one place the assistant asks for the default model and decides how it is masked (owner decision Q3): no model gives null; a model
/// that is not local, with the switch on, is wrapped and gets a pseudonymising session; with the switch off, or when the base URL of
/// the model is local, the plain provider and the pass-through session are used and the dictionary is not even read. A model named
/// like a cloud model is never local, and a failing dictionary stops the turn before any provider is touched.
/// </summary>
[TestFixture]
public class AssistantLlmResolverTests
{
    private const string ModelId = "test-model";
    private const string CloudUrl = "https://llm.example.com/v1/";
    private const int Budget = 1000;

    private ILlmProviderFactory _factory = null!;
    private IDistillSettingsProvider _settings = null!;
    private IPseudonymDictionarySource _dictionary = null!;
    private ILLMProvider _provider = null!;
    private AssistantLlmResolver _resolver = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = Substitute.For<ILlmProviderFactory>();
        _settings = Substitute.For<IDistillSettingsProvider>();
        _dictionary = Substitute.For<IPseudonymDictionarySource>();
        _provider = Substitute.For<ILLMProvider>();
        _dictionary.BuildAsync(Arg.Any<CancellationToken>()).Returns(PseudonymDictionary.Empty);
        UseSwitch(true);
        _resolver = new AssistantLlmResolver(_factory, _settings, _dictionary);
    }

    [Test]
    public async Task Without_a_default_model_nothing_is_resolved_and_nothing_is_read()
    {
        _factory.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns((ConfiguredLlm?)null);

        (await _resolver.ResolveAsync(CancellationToken.None)).ShouldBeNull();
        await _dictionary.DidNotReceiveWithAnyArgs().BuildAsync(default);
    }

    [Test]
    public async Task A_cloud_model_with_the_switch_on_is_wrapped_and_masked()
    {
        UseModel(CloudUrl, ModelId);

        var llm = await _resolver.ResolveAsync(CancellationToken.None);

        llm!.Provider.ShouldBeOfType<PseudonymizingLlmProvider>();
        llm.Session.ShouldBeOfType<PseudonymSession>();
        llm.Session.IsActive.ShouldBeTrue();
        llm.ApiModelId.ShouldBe(ModelId);
        await _dictionary.Received(1).BuildAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_model_without_a_candidate_url_is_a_cloud_model()
    {
        UseModel(null, ModelId);

        var llm = await _resolver.ResolveAsync(CancellationToken.None);

        llm!.Provider.ShouldBeOfType<PseudonymizingLlmProvider>();
    }

    [TestCase("http://localhost:11434/v1", "llama3")]
    [TestCase("http://ollama:11434/v1", "llama3")]
    [TestCase("http://192.168.1.20:1234/v1", "qwen")]
    [TestCase("http://10.1.2.3/v1", "qwen")]
    [TestCase("http://host.docker.internal:11434", "llama3")]
    [TestCase("http://litellm:4000/v1", "gpt-4o")]
    [TestCase("http://litellm.:4000/v1", "gpt-4o")]
    public async Task A_model_at_a_local_base_url_is_not_masked_and_the_dictionary_is_not_read(string baseUrl, string modelId)
    {
        UseModel(baseUrl, modelId);

        var llm = await _resolver.ResolveAsync(CancellationToken.None);

        llm!.Provider.ShouldBeSameAs(_provider);
        llm.Session.ShouldBeOfType<PassThroughPseudonymSession>();
        llm.Session.IsActive.ShouldBeFalse();
        await _dictionary.DidNotReceiveWithAnyArgs().BuildAsync(default);
    }

    [TestCase("http://localhost:11434/v1", "gpt-oss:120b-cloud")]
    [TestCase("http://localhost:11434/v1", "kimi-k2:1t-CLOUD")]
    [TestCase("http://172.32.0.1/v1", "llama3")]
    [TestCase("https://localhost@api.example.com/v1", "llama3")]
    [TestCase("http://litellm.lan:4000/v1", "gpt-4o")]
    [TestCase("http://litellm.example.org:4000/v1", "gpt-4o")]
    public async Task A_model_that_only_looks_local_is_masked(string baseUrl, string modelId)
    {
        UseModel(baseUrl, modelId);

        var llm = await _resolver.ResolveAsync(CancellationToken.None);

        llm!.Provider.ShouldBeOfType<PseudonymizingLlmProvider>();
        llm.Session.IsActive.ShouldBeTrue();
    }

    [TestCase(CloudUrl)]
    [TestCase("http://localhost:11434/v1")]
    public async Task With_the_switch_off_nothing_is_masked_and_the_dictionary_is_not_read(string baseUrl)
    {
        UseSwitch(false);
        UseModel(baseUrl, ModelId);

        var llm = await _resolver.ResolveAsync(CancellationToken.None);

        llm!.Provider.ShouldBeSameAs(_provider);
        llm.Session.IsActive.ShouldBeFalse();
        await _dictionary.DidNotReceiveWithAnyArgs().BuildAsync(default);
    }

    [Test]
    public async Task A_failing_dictionary_stops_the_resolution()
    {
        UseModel(CloudUrl, ModelId);
        _dictionary.BuildAsync(Arg.Any<CancellationToken>()).Returns<Task<PseudonymDictionary>>(_ => throw new InvalidOperationException("dictionary failed"));

        await Should.ThrowAsync<InvalidOperationException>(() => _resolver.ResolveAsync(CancellationToken.None));
    }

    private void UseSwitch(bool on) =>
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveDistillSettings("en", Budget, on));

    private void UseModel(string? candidateBaseUrl, string modelId) =>
        _factory.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns(new ConfiguredLlm(_provider, modelId, candidateBaseUrl));
}
