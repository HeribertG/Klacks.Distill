// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The proof on the wire at the level of the turn: a whole turn (an old thread with real names, a question with names and a phone
/// number, a skill result with a sender the dictionary does not know, a mail address, a phone number, a link and an IBAN) runs through
/// the turn service, the decorator the resolver makes for a cloud model and a real provider class (the generic OpenAI-compatible one and the Anthropic one) into a
/// recording HTTP handler. The body of every request of every round, read raw and decoded from JSON, holds none of the listed plain
/// values; the model's answers carry tokens and the owner's events and the stored thread carry the real values. The same requests sent
/// through the non-streaming path of the decorator are clean too. For a model at a local address the resolver
/// gives the plain provider and the pass-through session, and the same turn shows the values on the wire, so the check is sharp.
/// </summary>
[TestFixture]
public class AssistantWireTests
{
    private const string ApiKey = "test-key";
    private const string ModelId = "test-model";
    private const string CloudBaseUrl = "https://llm.example.com/v1/";
    private const string LocalBaseUrl = "http://localhost:11434/v1";
    private const string Question = "What did Anna Meier ask? Her number is 079 123 45 67.";
    private const string OldQuestion = "Show Hans Müller";
    private const string OldAnswer = "Hans Müller (hans.mueller@example.ch) wrote about an invoice.";
    private const int ChunkSizeBytes = 17;

    private static readonly string[] ForbiddenAscii =
    [
        "Anna", "Meier", "Hans", "hans.mueller", "example.ch", "079 123", "123 45 67", "555 12 34", "example.org", "pay?id", "Peter", "Zufall",
        "peter.zufall", "CH93", "0076 2011", "Private box", "mail-host",
    ];

    private static readonly string[] ForbiddenDecoded = ["Müller", "Mueller"];

    private static readonly PseudonymDictionary People = PseudonymDictionary.Build(["Anna Meier", "Hans Müller"], ["imap.mail-host.example"], []);

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task No_forbidden_plain_value_is_on_the_wire_in_any_round(Type providerType, string providerId, bool anthropic)
    {
        var (harness, tap, handler) = Build(providerType, providerId, anthropic, masked: true);

        var code = await harness.RunAsync(Question);

        code.ShouldBeNull();
        harness.Sink.ErrorCode.ShouldBeNull();
        handler.Bodies.Count.ShouldBe(2);
        foreach (var body in handler.Bodies)
        {
            AssertClean(body);
        }

        var decoded = handler.Bodies.SelectMany(DecodedStrings).ToList();
        decoded.ShouldContain(text => text.Contains("NAME-0002", StringComparison.Ordinal));
        decoded.ShouldContain(text => text.Contains("NAME-0003", StringComparison.Ordinal));
        decoded.ShouldContain(text => text.Contains("MAIL-0002", StringComparison.Ordinal));
        tap.Requests.Count.ShouldBe(2);
    }

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task The_answer_events_and_the_stored_history_are_plain_text(Type providerType, string providerId, bool anthropic)
    {
        var (harness, _, _) = Build(providerType, providerId, anthropic, masked: true);

        await harness.RunAsync(Question);

        harness.Sink.Text.ShouldEndWith("Anna Meier asked. Peter Zufall wrote from peter.zufall@example.org.");
        harness.Sink.Text.ShouldNotContain("NAME-");
        harness.History.Stored.Count.ShouldBe(4);
        harness.History.Stored[^2].Content.ShouldBe(Question);
        harness.History.Stored[^1].Content.ShouldBe(harness.Sink.Text);
    }

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task The_same_requests_through_the_non_streaming_path_are_clean_too(Type providerType, string providerId, bool anthropic)
    {
        var (harness, tap, _) = Build(providerType, providerId, anthropic, masked: true);
        await harness.RunAsync(Question);
        var replay = new JsonBodyRecordingHandler();
        var decorator = new PseudonymizingLlmProvider(CreateProvider(providerType, providerId, replay), harness.Session);

        foreach (var request in tap.Requests)
        {
            await decorator.ProcessAsync(request);
        }

        replay.Bodies.Count.ShouldBe(2);
        foreach (var body in replay.Bodies)
        {
            AssertClean(body);
        }
    }

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task For_a_local_model_the_values_are_on_the_wire(Type providerType, string providerId, bool anthropic)
    {
        var (harness, _, handler) = Build(providerType, providerId, anthropic, masked: false);

        await harness.RunAsync(Question);

        var all = string.Concat(handler.Bodies);
        foreach (var value in new[] { "Anna", "Meier", "079 123", "Peter", "Zufall", "example.org", "hans.mueller" })
        {
            all.ShouldContain(value, Case.Insensitive, value);
        }

        handler.Bodies.SelectMany(DecodedStrings).ShouldContain(text => text.Contains("Müller", StringComparison.Ordinal));
    }

    private static void AssertClean(string body)
    {
        foreach (var value in ForbiddenAscii)
        {
            body.ShouldNotContain(value, Case.Insensitive, value);
        }

        var decoded = DecodedStrings(body);
        decoded.ShouldNotBeEmpty();
        foreach (var value in ForbiddenAscii.Concat(ForbiddenDecoded))
        {
            decoded.Where(text => text.Contains(value, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty(value);
        }
    }

    private static (AssistantTurnHarness Harness, RequestTapProvider Tap, SequenceSseHttpMessageHandler Handler) Build(
        Type providerType, string providerId, bool anthropic, bool masked)
    {
        var handler = new SequenceSseHttpMessageHandler(
            [ToolRound(anthropic), AnswerRound(anthropic, masked)], ChunkSizeBytes);
        var real = CreateProvider(providerType, providerId, handler);
        var factory = Substitute.For<ILlmProviderFactory>();
        factory.ResolveDefaultAsync(Arg.Any<CancellationToken>()).Returns(new ConfiguredLlm(real, ModelId, masked ? CloudBaseUrl : LocalBaseUrl));
        var dictionary = Substitute.For<IPseudonymDictionarySource>();
        dictionary.BuildAsync(Arg.Any<CancellationToken>()).Returns(People);
        var resolved = new AssistantLlmResolver(factory, dictionary).ResolveAsync(CancellationToken.None).GetAwaiter().GetResult()!;
        var session = resolved.Session;
        var tap = new RequestTapProvider(resolved.Provider);
        var notes = new FakeAssistantSkill(
            AssistantSkillNames.ListNotes,
            _ => SkillResult.Ok(
                new
                {
                    Items = new[]
                    {
                        new
                        {
                            SenderName = "Peter Zufall",
                            SenderAddress = "peter.zufall@example.org",
                            AccountName = "Private box",
                            Topic = "Invoice for Anna Meier",
                            Gist = "Call +41 79 555 12 34, see https://example.org/pay?id=1, IBAN CH93 0076 2011 6238 5295 7",
                        },
                    },
                },
                containsExternalContent: true));
        var harness = new AssistantTurnHarness(tap, session, notes);
        harness.History.Stored.Add(Stored(AssistantRole.User, OldQuestion));
        harness.History.Stored.Add(Stored(AssistantRole.Assistant, OldAnswer));
        return (harness, tap, handler);
    }

    private static AssistantMessage Stored(AssistantRole role, string content) =>
        new() { Id = Guid.NewGuid(), Role = role, Content = content, CreatedUtc = DateTime.UtcNow };

    private static string ToolRound(bool anthropic) =>
        anthropic
            ? AnthropicBody(["Looking it up."], AssistantSkillNames.ListNotes)
            : OpenAiToolBody("Looking it up.", AssistantSkillNames.ListNotes);

    private static string AnswerRound(bool anthropic, bool masked)
    {
        var pieces = masked
            ? new[] { "NAME-00", "02 asked. NAME-0003 wrote ", "from MAIL-0002." }
            : new[] { "Anna Meier asked. Peter Zufall wrote ", "from peter.zufall@example.org." };
        return anthropic ? AnthropicBody(pieces, null) : OpenAiBody(pieces);
    }

    internal static ILLMProvider CreateProvider(Type providerType, string providerId, HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(CapturingLogger<>));
        services.AddSingleton<LogCapture>();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(services.BuildServiceProvider(), providerType, new HttpClient(handler));
        provider.Configure(new LLMProvider
        {
            ProviderId = providerId,
            ProviderName = providerId,
            ApiKey = ApiKey,
            BaseUrl = "https://llm.example.test/v1/",
            ApiVersion = "2023-06-01",
            IsEnabled = true,
            RequiresApiKey = true,
        });
        return provider;
    }

    internal static List<string> DecodedStrings(string json)
    {
        var strings = new List<string>();
        using var document = JsonDocument.Parse(json);
        Collect(document.RootElement, strings);
        return strings;
    }

    private static void Collect(JsonElement element, List<string> strings)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                strings.Add(element.GetString() ?? string.Empty);
                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    strings.Add(property.Name);
                    Collect(property.Value, strings);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, strings);
                }

                break;
        }
    }

    internal static string OpenAiBody(string[] pieces) =>
        string.Concat(pieces.Select(piece => Data(new { choices = new[] { new { index = 0, delta = new { content = piece }, finish_reason = (string?)null } } })))
        + Data(new { choices = new[] { new { index = 0, delta = new { }, finish_reason = "stop" } } })
        + "data: [DONE]\n\n";

    internal static string OpenAiToolBody(string content, string tool) =>
        Data(new { choices = new[] { new { index = 0, delta = new { content }, finish_reason = (string?)null } } })
        + Data(new
        {
            choices = new[]
            {
                new
                {
                    index = 0,
                    delta = new { tool_calls = new[] { new { index = 0, id = "call_1", type = "function", function = new { name = tool, arguments = "{}" } } } },
                    finish_reason = (string?)null,
                },
            },
        })
        + Data(new { choices = new[] { new { index = 0, delta = new { }, finish_reason = "tool_calls" } } })
        + "data: [DONE]\n\n";

    internal static string AnthropicBody(string[] pieces, string? tool)
    {
        var lines = new List<string>
        {
            Event("message_start", new { type = "message_start", message = new { usage = new { input_tokens = 11, output_tokens = 1 } } }),
            Event("content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "text", text = string.Empty } }),
        };
        lines.AddRange(pieces.Select(piece => Event(
            "content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = piece } })));
        lines.Add(Event("content_block_stop", new { type = "content_block_stop", index = 0 }));
        if (tool is not null)
        {
            lines.Add(Event("content_block_start", new { type = "content_block_start", index = 1, content_block = new { type = "tool_use", id = "toolu_1", name = tool } }));
            lines.Add(Event("content_block_delta", new { type = "content_block_delta", index = 1, delta = new { type = "input_json_delta", partial_json = "{}" } }));
            lines.Add(Event("content_block_stop", new { type = "content_block_stop", index = 1 }));
        }

        lines.Add(Event("message_delta", new { type = "message_delta", delta = new { stop_reason = tool is null ? "end_turn" : "tool_use" }, usage = new { output_tokens = 20 } }));
        lines.Add(Event("message_stop", new { type = "message_stop" }));
        return string.Concat(lines);
    }

    private static string Event(string name, object data) => $"event: {name}\n{Data(data).TrimEnd('\n')}\n\n";

    private static string Data(object data) => $"data: {JsonSerializer.Serialize(data)}\n\n";

    private sealed class JsonBodyRecordingHandler : HttpMessageHandler
    {
        internal List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }
    }
}
