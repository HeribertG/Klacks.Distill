// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one web search of the provider discovery: who may search, when the budget and the day cap stop it, what every kind of answer
/// costs, and that a charge is written at once whatever happens afterwards. The provider is a fake; nothing leaves the process.
/// </summary>
[TestFixture]
public class ProviderWebSearchTests
{
    private const int InputTokens = 1000;
    private const int OutputTokens = 200;
    private const int LargeBudget = 10_000_000;
    private const string ValidAnswer =
        "{\"candidates\":[{\"name\":\"Example\",\"baseUrl\":\"https://api.example.com/v1\",\"docsUrl\":\"\",\"requiresApiKey\":true}]}";

    private static readonly DateOnly Today = new(2026, 11, 30);

    private ILlmSettingsRepository _settings = null!;
    private ILlmUsageRepository _usage = null!;
    private IDistillClock _clock = null!;
    private IDistillSettingsProvider _distillSettings = null!;
    private UsageRecordingBreaker _breaker = null!;
    private FakeProviderWebSearchClient _client = null!;
    private int _budget;
    private int _usedTokens;
    private int _searchesToday;

    [SetUp]
    public void SetUp()
    {
        _budget = LargeBudget;
        _usedTokens = 0;
        _searchesToday = 0;
        _settings = Substitute.For<ILlmSettingsRepository>();
        UseDefaultModel(LlmProviderIds.Anthropic);
        _usage = Substitute.For<ILlmUsageRepository>();
        _usage.GetTotalTokensAsync(Today, Arg.Any<CancellationToken>()).Returns(_ => _usedTokens);
        _usage.GetWebSearchCountAsync(Today, Arg.Any<CancellationToken>()).Returns(_ => _searchesToday);
        _clock = Substitute.For<IDistillClock>();
        _clock.Today.Returns(Today);
        _distillSettings = Substitute.For<IDistillSettingsProvider>();
        _distillSettings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => new EffectiveDistillSettings("de", _budget, StartGreetingMode.Model));
        _breaker = new UsageRecordingBreaker();
        _client = new FakeProviderWebSearchClient { Answer = Answered(ValidAnswer) };
    }

    [Test]
    public async Task Without_a_default_model_nothing_is_searched()
    {
        _settings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns((LlmModelSetting?)null);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.NotConfigured);
        run.Proposals.ShouldBeEmpty();
        run.TokensCharged.ShouldBe(0);
        _client.Calls.ShouldBeEmpty();
    }

    [TestCase("groq")]
    [TestCase("openai")]
    [TestCase("google")]
    [TestCase("mistral")]
    [TestCase("ollama")]
    public async Task A_default_model_of_a_provider_without_a_search_adapter_is_not_configured(string providerId)
    {
        UseDefaultModel(providerId);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.NotConfigured);
        _client.Calls.ShouldBeEmpty();
        await _usage.DidNotReceiveWithAnyArgs().AddWebSearchAsync(default, default, default, default);
    }

    [Test]
    public async Task A_disabled_provider_a_missing_key_or_a_disabled_model_is_not_configured()
    {
        UseDefaultModel(LlmProviderIds.DeepSeek, providerEnabled: false);
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.NotConfigured);

        UseDefaultModel(LlmProviderIds.DeepSeek, protectedKey: null);
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.NotConfigured);

        UseDefaultModel(LlmProviderIds.DeepSeek, modelEnabled: false);
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.NotConfigured);

        _client.Calls.ShouldBeEmpty();
    }

    [Test]
    public void The_estimate_is_the_prompt_plus_three_results_of_8000_the_output_limit_and_for_anthropic_three_fees_of_20000()
    {
        const int threeResults = 24_000;
        const int outputLimit = 2_000;
        const int threeAnthropicFees = 60_000;

        WebSearchCost.Estimate(WebSearchAdapter.DeepSeek).ShouldBe(WebSearchLimits.Prompt.Length + threeResults + outputLimit);
        WebSearchCost.Estimate(WebSearchAdapter.Anthropic).ShouldBe(WebSearchLimits.Prompt.Length + threeResults + outputLimit + threeAnthropicFees);
    }

    [Test]
    public async Task A_budget_of_zero_stops_the_search_before_any_call()
    {
        _budget = 0;

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);
        _client.Calls.ShouldBeEmpty();
        await _usage.DidNotReceiveWithAnyArgs().AddWebSearchAsync(default, default, default, default);
    }

    [Test]
    public async Task The_search_runs_when_the_estimate_just_fits_the_rest_of_the_day_and_not_one_token_less()
    {
        var estimate = WebSearchCost.Estimate(WebSearchAdapter.Anthropic);
        _budget = estimate;
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.Done);

        _budget = estimate - 1;
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);

        _budget = estimate + 10;
        _usedTokens = 11;
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);

        _client.Calls.Count.ShouldBe(1);
    }

    [Test]
    public async Task Tokens_the_process_could_not_store_count_against_the_estimate()
    {
        var estimate = WebSearchCost.Estimate(WebSearchAdapter.Anthropic);
        _budget = estimate;
        _breaker.RecordFailedWrite(Today, 1, 0);

        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);
        _client.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_closed_usage_gate_stops_the_search()
    {
        for (var index = 0; index < PipelineDefaults.FailedUsageWritesBeforeModelGateCloses; index++)
        {
            _breaker.RecordFailedWrite(Today.AddDays(-1), 1, 0);
        }

        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);
        _client.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task The_third_search_of_the_day_runs_and_the_fourth_is_skipped_without_a_call()
    {
        _searchesToday = WebSearchLimits.MaxPerDay - 1;
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.Done);

        _searchesToday = WebSearchLimits.MaxPerDay;
        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);
        run.TokensCharged.ShouldBe(0);
        _client.Calls.Count.ShouldBe(1);
    }

    [Test]
    public async Task An_answer_whose_usage_shows_no_search_is_failed_but_charged_with_its_tokens()
    {
        _client.Answer = new WebSearchAnswer(WebSearchCallOutcome.Answered, ValidAnswer, InputTokens, OutputTokens, Searched: false);

        var run = await RunAsync();

        var equivalent = WebSearchLimits.MaxUsesPerCall * WebSearchLimits.AnthropicTokenEquivalent;
        run.Outcome.ShouldBe(WebSearchAvailability.Failed);
        run.Proposals.ShouldBeEmpty();
        run.TokensCharged.ShouldBe(InputTokens + OutputTokens + equivalent);
    }

    [Test]
    public async Task A_deepseek_search_uses_the_search_model_of_deepseek_whatever_the_default_model_is()
    {
        UseDefaultModel(LlmProviderIds.DeepSeek);
        _client.Answer = Answered(ValidAnswer, InputTokens, OutputTokens);

        await RunAsync();

        _client.Calls.ShouldBe([(LlmProviderIds.DeepSeek, WebSearchLimits.DeepSeekSearchModel)]);
    }

    [Test]
    public async Task An_anthropic_answer_is_charged_with_its_tokens_plus_the_fee_equivalent_of_every_possible_search()
    {
        _client.Answer = Answered(ValidAnswer, InputTokens, OutputTokens);

        var run = await RunAsync();

        var equivalent = WebSearchLimits.MaxUsesPerCall * WebSearchLimits.AnthropicTokenEquivalent;
        run.Outcome.ShouldBe(WebSearchAvailability.Done);
        run.Proposals.Single().ProviderId.ShouldBe("web-api-example-com");
        run.TokensCharged.ShouldBe(InputTokens + OutputTokens + equivalent);
        _client.Calls.ShouldBe([(LlmProviderIds.Anthropic, "model-api")]);
        await _usage.Received(1).AddWebSearchAsync(Today, InputTokens + equivalent, OutputTokens, CancellationToken.None);
    }

    [Test]
    public async Task A_deepseek_answer_is_charged_with_its_real_tokens_only()
    {
        UseDefaultModel(LlmProviderIds.DeepSeek);
        _client.Answer = Answered(ValidAnswer, InputTokens, OutputTokens);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Done);
        run.TokensCharged.ShouldBe(InputTokens + OutputTokens);
        await _usage.Received(1).AddWebSearchAsync(Today, InputTokens, OutputTokens, CancellationToken.None);
    }

    [Test]
    public async Task An_answer_with_no_candidates_is_done()
    {
        _client.Answer = Answered("{\"candidates\":[]}", InputTokens, OutputTokens);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Done);
        run.Proposals.ShouldBeEmpty();
    }

    [TestCase(WebSearchCallOutcome.NotSent)]
    [TestCase(WebSearchCallOutcome.Refused)]
    public async Task A_call_that_was_never_sent_or_was_refused_fails_and_costs_nothing(WebSearchCallOutcome outcome)
    {
        _client.Answer = new WebSearchAnswer(outcome);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Failed);
        run.TokensCharged.ShouldBe(0);
        await _usage.DidNotReceiveWithAnyArgs().AddWebSearchAsync(default, default, default, default);
    }

    [Test]
    public async Task A_sent_call_without_a_usable_answer_counts_the_whole_estimate_and_one_search()
    {
        var estimate = WebSearchCost.Estimate(WebSearchAdapter.Anthropic);
        _client.Answer = new WebSearchAnswer(WebSearchCallOutcome.Unconfirmed);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Failed);
        run.TokensCharged.ShouldBe(estimate);
        await _usage.Received(1).AddWebSearchAsync(
            Today, estimate - WebSearchLimits.MaxOutputTokens, WebSearchLimits.MaxOutputTokens, CancellationToken.None);
    }

    [Test]
    public async Task An_answer_that_reports_no_usage_counts_the_whole_estimate()
    {
        var estimate = WebSearchCost.Estimate(WebSearchAdapter.Anthropic);
        _client.Answer = Answered(ValidAnswer);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Done);
        run.TokensCharged.ShouldBe(estimate);
    }

    [TestCase("not json at all")]
    [TestCase("{\"candidates\":\"none\"}")]
    public async Task An_answer_that_is_not_the_fixed_shape_fails_but_is_still_charged(string text)
    {
        _client.Answer = Answered(text, InputTokens, OutputTokens);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Failed);
        run.Proposals.ShouldBeEmpty();
        run.TokensCharged.ShouldBeGreaterThan(0);
        await _usage.Received(1).AddWebSearchAsync(Today, Arg.Any<int>(), Arg.Any<int>(), CancellationToken.None);
    }

    [Test]
    public async Task A_cancelled_call_writes_the_whole_estimate_before_the_cancellation_leaves()
    {
        var estimate = WebSearchCost.Estimate(WebSearchAdapter.Anthropic);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        _client.Throws = new OperationCanceledException(cancellation.Token);

        await Should.ThrowAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));

        await _usage.Received(1).AddWebSearchAsync(
            Today, estimate - WebSearchLimits.MaxOutputTokens, WebSearchLimits.MaxOutputTokens, CancellationToken.None);
    }

    [Test]
    public async Task A_charge_that_cannot_be_stored_is_kept_in_memory_and_the_search_still_finishes()
    {
        _usage.AddWebSearchAsync(Arg.Any<DateOnly>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Throws(new UsageStorageException(new InvalidOperationException("disk")));
        _client.Answer = Answered(ValidAnswer, InputTokens, OutputTokens);

        var run = await RunAsync();

        run.Outcome.ShouldBe(WebSearchAvailability.Done);
        _breaker.UnwrittenTokens(Today).ShouldBe(run.TokensCharged);
    }

    [Test]
    public async Task A_search_whose_charge_could_not_be_stored_still_counts_toward_the_day_cap()
    {
        _usage.AddWebSearchAsync(Arg.Any<DateOnly>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Throws(new UsageStorageException(new InvalidOperationException("disk")));
        _searchesToday = WebSearchLimits.MaxPerDay - 1;
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.Done);

        var second = await RunAsync();

        second.Outcome.ShouldBe(WebSearchAvailability.SkippedBudget);
        _client.Calls.Count.ShouldBe(1);
    }

    [Test]
    public async Task Searches_whose_charge_could_not_be_stored_on_an_earlier_day_do_not_count_today()
    {
        _usage.AddWebSearchAsync(Arg.Any<DateOnly>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Throws(new UsageStorageException(new InvalidOperationException("disk")));
        _searchesToday = WebSearchLimits.MaxPerDay - 1;
        _clock.Today.Returns(Today.AddDays(-1));
        _usage.GetTotalTokensAsync(Today.AddDays(-1), Arg.Any<CancellationToken>()).Returns(0);
        _usage.GetWebSearchCountAsync(Today.AddDays(-1), Arg.Any<CancellationToken>()).Returns(0);
        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.Done);
        _clock.Today.Returns(Today);

        (await RunAsync()).Outcome.ShouldBe(WebSearchAvailability.Done);
    }

    private static WebSearchAnswer Answered(string text, int? inputTokens = null, int? outputTokens = null) =>
        new(WebSearchCallOutcome.Answered, text, inputTokens, outputTokens, Searched: true);

    private void UseDefaultModel(string providerId, bool providerEnabled = true, string? protectedKey = "protected", bool modelEnabled = true)
    {
        var model = new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "model", ModelName = "Model", ApiModelId = "model-api", ProviderId = providerId, IsEnabled = modelEnabled,
            IsDefault = true,
        };
        var provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://api.example.org/v1/",
            RequiresApiKey = true, ProtectedApiKey = protectedKey, IsEnabled = providerEnabled,
        };
        _settings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(model);
        _settings.FindProviderAsync(providerId, Arg.Any<CancellationToken>()).Returns(provider);
    }

    private Task<WebSearchRun> RunAsync(CancellationToken cancellationToken = default) =>
        new ProviderWebSearch(_settings, _client, _usage, _clock, _distillSettings, _breaker, NullLogger<ProviderWebSearch>.Instance)
            .RunAsync(cancellationToken);
}
