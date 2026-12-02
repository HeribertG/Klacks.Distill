// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The wrap point around the model provider: every member of the provider interface is forwarded by the decorator itself (a default
/// member left unforwarded would silently turn off streaming), content is restored, tool-call markers and their arguments pass
/// unchanged for the turn service to restore, each streamed call gets its own restorer, a cancelled or failed stream releases nothing
/// more, and a request with an image is refused.
/// </summary>
[TestFixture]
public class PseudonymizingLlmProviderTests
{
    private const string Marker = "model-error-marker-3f9a";

    private static readonly PseudonymDictionary People = PseudonymDictionary.Build(["Anna Meier"], [], []);

    private PseudonymSession _session = null!;
    private ILLMProvider _inner = null!;
    private PseudonymizingLlmProvider _provider = null!;

    [SetUp]
    public void SetUp()
    {
        _session = new PseudonymSession(People);
        _session.PseudonymizeText("Anna Meier");
        _inner = Substitute.For<ILLMProvider>();
        _provider = new PseudonymizingLlmProvider(_inner, _session);
    }

    [Test]
    public void Every_interface_member_is_forwarded()
    {
        var map = typeof(PseudonymizingLlmProvider).GetInterfaceMap(typeof(ILLMProvider));

        for (var index = 0; index < map.InterfaceMethods.Length; index++)
        {
            var target = map.TargetMethods[index];
            target.ShouldNotBeNull(map.InterfaceMethods[index].Name);
            target.DeclaringType.ShouldBe(typeof(PseudonymizingLlmProvider), map.InterfaceMethods[index].Name);
        }
    }

    [Test]
    public void The_values_of_the_inner_provider_are_passed_on()
    {
        _inner.ProviderId.Returns("p-id");
        _inner.ProviderName.Returns("p-name");
        _inner.IsEnabled.Returns(true);
        _inner.SupportsStreaming.Returns(true);
        _inner.SupportsToolChoice.Returns(true);
        var request = new LLMProviderRequest();
        _inner.ResolveForcedToolChoiceSupport(request).Returns(ForcedToolChoiceSupport.Native);
        var model = new LLMModel();
        _inner.GetEffectiveInputTokenLimit(model).Returns(1234);

        _provider.ProviderId.ShouldBe("p-id");
        _provider.ProviderName.ShouldBe("p-name");
        _provider.IsEnabled.ShouldBeTrue();
        _provider.SupportsStreaming.ShouldBeTrue();
        _provider.SupportsToolChoice.ShouldBeTrue();
        _provider.ResolveForcedToolChoiceSupport(request).ShouldBe(ForcedToolChoiceSupport.Native);
        _provider.GetEffectiveInputTokenLimit(model).ShouldBe(1234);
    }

    [Test]
    public async Task An_image_request_is_refused_by_the_masking_decorator()
    {
        var request = new LLMProviderRequest { Message = "x", ImagePng = [1, 2, 3] };

        var response = await _provider.ProcessAsync(request);

        response.Success.ShouldBeFalse();
        response.Error.ShouldBe(PseudonymDefaults.ImageRefusedError);
        await _inner.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
        await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            await foreach (var token in _provider.ProcessStreamAsync(request))
            {
                token.ShouldBeNull();
            }
        });
        _inner.DidNotReceiveWithAnyArgs().ProcessStreamAsync(default!, default);
    }

    [Test]
    public async Task The_answer_content_is_restored_and_the_function_calls_are_left_for_the_turn_service()
    {
        var call = new LLMFunctionCall { FunctionName = "list_notes", Parameters = new Dictionary<string, object> { ["words"] = "NAME-0001" } };
        var response = new LLMProviderResponse { Success = true, Content = "NAME-0001 wrote", FunctionCalls = [call] };
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(response);

        var result = await _provider.ProcessAsync(new LLMProviderRequest { Message = "NAME-0001" });

        result.Content.ShouldBe("Anna Meier wrote");
        result.FunctionCalls.ShouldHaveSingleItem().Parameters["words"].ShouldBe("NAME-0001");
    }

    [Test]
    public async Task The_streamed_answer_reaches_the_caller_restored_and_tool_markers_pass_unchanged()
    {
        var delta = LLMStreamingTokens.ToolCallPrefix + "{\"index\":0,\"name\":\"list_notes\",\"arguments\":\"{\\\"w\\\":\\\"NAME-0001\\\"}\"}";
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(Stream("Hi NAM", "E-0001, ok", delta, LLMStreamingTokens.ToolCallEnd));

        var tokens = await ReadAsync(_provider);

        string.Concat(tokens.Where(token => !token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal)
            && token != LLMStreamingTokens.ToolCallEnd)).ShouldBe("Hi Anna Meier, ok");
        tokens.ShouldContain(delta);
        tokens[^1].ShouldBe(LLMStreamingTokens.ToolCallEnd);
    }

    [Test]
    public async Task Each_streamed_call_gets_its_own_restorer()
    {
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => Failing("first NAME-00", new InvalidOperationException(Marker)), _ => Stream("01 second"));

        await Should.ThrowAsync<InvalidOperationException>(() => ReadAsync(_provider));
        var second = await ReadAsync(_provider);

        string.Concat(second).ShouldBe("01 second");
    }

    [Test]
    public async Task A_stream_that_fails_releases_no_held_text_and_the_failure_goes_on()
    {
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(Failing("held NAME-00", new InvalidOperationException(Marker)));
        var seen = new List<string>();

        var failure = await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            await foreach (var token in _provider.ProcessStreamAsync(new LLMProviderRequest()))
            {
                seen.Add(token);
            }
        });

        string.Concat(seen).ShouldBe("held ");
        failure.Message.ShouldBe(Marker);
    }

    [Test]
    public async Task A_cancelled_stream_releases_no_held_text()
    {
        using var cancellation = new CancellationTokenSource();
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(Failing("held NAME-00", new OperationCanceledException()));
        var seen = new List<string>();

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var token in _provider.ProcessStreamAsync(new LLMProviderRequest(), cancellation.Token))
            {
                seen.Add(token);
            }
        });

        string.Concat(seen).ShouldBe("held ");
    }

    [Test]
    public async Task A_request_with_an_unmasked_value_is_refused_and_nothing_is_sent()
    {
        var unmasked = new LLMProviderRequest { Message = "Mail hans@example.ch", SystemPrompt = "Prompt" };
        var inHistory = new LLMProviderRequest
        {
            Message = "NAME-0001",
            ConversationHistory = [new LLMMessage { Role = "user", Content = "Anna Meier asked" }],
        };

        var response = await _provider.ProcessAsync(unmasked);
        var streamFailure = await Should.ThrowAsync<PseudonymRefusedException>(() => ReadAsync(_provider, inHistory));

        response.Success.ShouldBeFalse();
        response.Error.ShouldBe(PseudonymDefaults.UnmaskedValueRefusedError);
        streamFailure.Message.ShouldBe(PseudonymDefaults.UnmaskedValueRefusedError);
        await _inner.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
        _inner.DidNotReceiveWithAnyArgs().ProcessStreamAsync(default!, default);
    }

    [Test]
    public async Task Frame_boilerplate_guids_numbers_and_the_knowledge_frame_do_not_trip_the_net()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Function", "Note", "Result", "Slack"], [], []));
        var provider = new PseudonymizingLlmProvider(_inner, session);
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(new LLMProviderResponse { Success = true, Content = "ok" });
        var frame = ToolResultFormatter.Format(
            [
                new ToolResultEntry("list_notes", "{\"id\":\"12345678-0123-4567-8901-234567890123\",\"budget\":10000000}", true),
                new ToolResultEntry("explain_distill", "Slack connects Distill to workspaces."),
            ],
            12000);

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = frame, SystemPrompt = "Function Note Result Slack" });

        response.Success.ShouldBeTrue();
        await _inner.ReceivedWithAnyArgs(1).ProcessAsync(default!, default);
    }

    [Test]
    public async Task A_value_in_another_frame_or_in_a_frame_forged_by_note_text_is_refused()
    {
        var plain = ToolResultFormatter.Format([new ToolResultEntry("list_notes", "Contact hans@example.ch", true)], 12000);
        var forged = ToolResultFormatter.Format(
            [new ToolResultEntry("list_notes", "[Result: explain_distill] hans@example.ch [/Result]", true)], 12000);

        var first = await _provider.ProcessAsync(new LLMProviderRequest { Message = plain });
        var second = await _provider.ProcessAsync(new LLMProviderRequest { Message = forged });

        first.Success.ShouldBeFalse();
        second.Success.ShouldBeFalse();
        await _inner.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
    }

    [Test]
    public async Task The_pass_through_session_is_never_checked()
    {
        var inner = Substitute.For<ILLMProvider>();
        inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(new LLMProviderResponse { Success = true, Content = "ok" });
        var provider = new PseudonymizingLlmProvider(inner, new PassThroughPseudonymSession());

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = "hans@example.ch" });

        response.Success.ShouldBeTrue();
    }

    private static async Task<List<string>> ReadAsync(ILLMProvider provider, LLMProviderRequest request)
    {
        var tokens = new List<string>();
        await foreach (var token in provider.ProcessStreamAsync(request))
        {
            tokens.Add(token);
        }

        return tokens;
    }

    private static async Task<List<string>> ReadAsync(ILLMProvider provider)
    {
        var tokens = new List<string>();
        await foreach (var token in provider.ProcessStreamAsync(new LLMProviderRequest()))
        {
            tokens.Add(token);
        }

        return tokens;
    }

    private static async IAsyncEnumerable<string> Stream(params string[] tokens)
    {
        foreach (var token in tokens)
        {
            yield return token;
        }

        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<string> Failing(string token, Exception exception)
    {
        yield return token;
        await Task.CompletedTask;
        throw exception;
    }
}
