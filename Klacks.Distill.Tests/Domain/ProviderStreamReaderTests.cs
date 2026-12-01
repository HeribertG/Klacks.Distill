// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Base;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class ProviderStreamReaderTests
{
    private const string Marker = "LEAKMARKER-5d1c90";
    private const string ModelId = "test-model";
    private const string FirstContent = "Looking";
    private const string SecondContent = " up notes";
    private static readonly TimeSpan ClockStep = TimeSpan.FromSeconds(10);

    private LogCapture _capture = null!;
    private ManualTimeProvider _time = null!;
    private ProviderStreamReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _capture = new LogCapture();
        _time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        _reader = new ProviderStreamReader(new CapturingLogger<ProviderStreamReader>(_capture), _time);
    }

    [Test]
    public async Task Content_tokens_reach_the_caller_and_the_accumulator()
    {
        var provider = new ScriptedStreamProvider([FirstContent, SecondContent]);

        var yielded = await ReadAsync(provider);

        yielded.ShouldBe([FirstContent, SecondContent]);
        _reader.Accumulator.AccumulatedContent.ShouldBe(FirstContent + SecondContent);
        _reader.Failed.ShouldBeFalse();
        _reader.Cancelled.ShouldBeFalse();
        _reader.HasToolEnd.ShouldBeFalse();
    }

    [Test]
    public async Task Deltas_over_several_chunks_assemble_one_call_and_never_reach_the_caller()
    {
        var provider = new ScriptedStreamProvider([
            Delta(0, "list_notes", string.Empty),
            Delta(0, null, "{\"state\":"),
            Delta(0, null, "\"open\"}"),
            LLMStreamingTokens.ToolCallEnd,
        ]);

        var yielded = await ReadAsync(provider);
        _reader.Accumulator.FinalizeFunctionCalls();

        yielded.ShouldBeEmpty();
        _reader.HasToolEnd.ShouldBeTrue();
        var call = _reader.Accumulator.FunctionCalls.ShouldHaveSingleItem();
        call.FunctionName.ShouldBe("list_notes");
        call.Parameters.Keys.ShouldBe(["state"]);
    }

    [Test]
    public async Task Two_indices_assemble_two_calls()
    {
        var provider = new ScriptedStreamProvider([
            Delta(0, "list_notes", "{}"),
            Delta(1, "get_note", "{\"id\":\"abc\"}"),
            LLMStreamingTokens.ToolCallEnd,
        ]);

        await ReadAsync(provider);
        _reader.Accumulator.FinalizeFunctionCalls();

        _reader.Accumulator.FunctionCalls.Select(call => call.FunctionName).ShouldBe(["list_notes", "get_note"]);
    }

    [Test]
    public async Task A_stream_that_ends_without_the_end_token_still_gives_complete_calls()
    {
        var provider = new ScriptedStreamProvider([Delta(0, "get_pipeline_status", "{}")]);

        await ReadAsync(provider);
        _reader.Accumulator.FinalizeFunctionCalls();

        _reader.HasToolEnd.ShouldBeFalse();
        _reader.Accumulator.FunctionCalls.ShouldHaveSingleItem().FunctionName.ShouldBe("get_pipeline_status");
        _reader.Failed.ShouldBeFalse();
    }

    [Test]
    public async Task Cancellation_marks_the_read_cancelled_and_logs_nothing()
    {
        var provider = new ScriptedStreamProvider([FirstContent, SecondContent, "more"]);
        using var cancellation = new CancellationTokenSource();
        var yielded = new List<string>();

        await foreach (var token in _reader.ReadAsync(provider, new LLMProviderRequest(), ModelId, cancellation.Token))
        {
            yielded.Add(token);
            await cancellation.CancelAsync();
        }

        yielded.ShouldBe([FirstContent]);
        _reader.Cancelled.ShouldBeTrue();
        _reader.Failed.ShouldBeFalse();
        _capture.Messages.ShouldBeEmpty();
        _capture.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_failing_provider_marks_the_read_failed_and_logs_the_exception_type_only()
    {
        var provider = new ScriptedStreamProvider([new InvalidOperationException("boom " + Marker)]);

        await ReadAsync(provider);

        _reader.Failed.ShouldBeTrue();
        provider.Calls.ShouldBe(1);
        _capture.Messages.ShouldNotBeEmpty();
        _capture.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _capture.Exceptions.ShouldBeEmpty();
        _capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_transient_failure_before_any_content_is_retried_and_leaves_no_trace_of_its_text()
    {
        var provider = new ScriptedStreamProvider(
            [Transient()],
            [FirstContent, SecondContent]);

        var yielded = await ReadAsync(provider);

        provider.Calls.ShouldBe(2);
        yielded.ShouldBe([FirstContent, SecondContent]);
        _reader.Failed.ShouldBeFalse();
        _capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_transient_failure_that_persists_ends_failed_after_the_retry_limit()
    {
        var provider = new ScriptedStreamProvider([Transient()]);

        await ReadAsync(provider);

        provider.Calls.ShouldBe(LLMRetryConstants.MaxTransientRetries + 1);
        _reader.Failed.ShouldBeTrue();
    }

    [Test]
    public async Task A_transient_failure_after_content_is_not_retried()
    {
        var provider = new ScriptedStreamProvider([FirstContent, Transient()]);

        var yielded = await ReadAsync(provider);

        provider.Calls.ShouldBe(1);
        yielded.ShouldBe([FirstContent]);
        _reader.Failed.ShouldBeTrue();
    }

    [Test]
    public async Task A_tool_call_token_that_is_not_json_is_skipped_without_logging_its_text()
    {
        var provider = new ScriptedStreamProvider([
            LLMStreamingTokens.ToolCallPrefix + "{not json " + Marker,
            FirstContent,
        ]);

        var yielded = await ReadAsync(provider);

        yielded.ShouldBe([FirstContent]);
        _reader.Failed.ShouldBeFalse();
        _capture.Messages.ShouldNotBeEmpty();
        _capture.AllText.Where(text => text.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_failed_call_keeps_the_exception_for_the_caller()
    {
        var failure = new InvalidOperationException(Marker);

        await ReadAsync(new ScriptedStreamProvider([failure]));

        _reader.Failed.ShouldBeTrue();
        _reader.Cause.ShouldBeSameAs(failure);
    }

    [Test]
    public async Task A_good_call_has_no_cause()
    {
        await ReadAsync(new ScriptedStreamProvider([FirstContent]));

        _reader.Failed.ShouldBeFalse();
        _reader.Cause.ShouldBeNull();
    }

    private static string Delta(int index, string? name, string arguments) =>
        LLMStreamingTokens.ToolCallPrefix + JsonSerializer.Serialize(new { toolCall = true, index, name, arguments });

    private static LLMProviderHttpException Transient() =>
        new("rate limited " + Marker, HttpStatusCode.TooManyRequests, false, true);

    private async Task<List<string>> ReadAsync(ILLMProvider provider)
    {
        var read = Task.Run(async () =>
        {
            var tokens = new List<string>();
            await foreach (var token in _reader.ReadAsync(provider, new LLMProviderRequest(), ModelId, CancellationToken.None))
            {
                tokens.Add(token);
            }

            return tokens;
        });

        while (!read.IsCompleted)
        {
            _time.Advance(ClockStep);
            await Task.Delay(1);
        }

        return await read;
    }
}
