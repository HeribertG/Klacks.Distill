// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using AssistantMessage = Klacks.Distill.Api.Domain.Services.Assistant.Providers.LLMMessage;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The proof on the wire: a request built through the session goes through the decorator and a real provider class (the generic
/// OpenAI-compatible one and the Anthropic one) into a recording HTTP handler. The bytes that would leave the installation, read raw
/// and decoded from JSON (a raw check alone misses "Müller", which the encoder writes as an escape), contain none of the listed plain
/// values of the owner's message, an old assistant answer from the history, a tool result and the account list; the recorded answer
/// stream carries tokens and the caller gets the restored text. The same request with the pass-through session shows the values on the
/// wire, so the check is sharp. The full-turn wire test, with the turn service in front, belongs to the turn service task.
/// </summary>
[TestFixture]
public class PseudonymizingProviderWireTests
{
    private const string Host = "imap.mail-host.example";
    private const string Iban = "CH93 0076 2011 6238 5295 7";
    private const string Mail = "anna.meier@example.ch";
    private const string Phone = "079 123 45 67";
    private const string Link = "https://example.org/secret/path";
    private const string ApiKey = "test-key";
    private const string AnthropicApiVersion = "2023-06-01";
    private const string ModelId = "test-model";
    private const string DistillPrompt = "You are the Distill assistant. You can only read.";
    private const int ChunkSizeBytes = 13;
    private const int Importance = 3;

    private static readonly string[] ForbiddenAscii =
        ["Anna", "Meier", "Hans", "anna.meier", "example.ch", Phone, "123 45 67", "CH93", "0076 2011", "example.org", "secret/path", Host, "mail-host"];

    private static readonly string[] ForbiddenDecoded = ["Müller", "Mueller"];

    private static readonly PseudonymDictionary Dictionary =
        PseudonymDictionary.Build(["Anna Meier", "Hans Müller"], [Host], []);

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task A_pseudonymised_request_carries_no_forbidden_plain_value(Type providerType, string providerId, bool anthropic)
    {
        var session = new PseudonymSession(Dictionary);
        var request = BuildRequest(session);
        var annaToken = session.PseudonymizeText("Anna Meier");
        var mailToken = session.PseudonymizeText(Mail);
        var handler = new RecordingSseHttpMessageHandler(Answer(anthropic, annaToken, mailToken), ChunkSizeBytes);
        var provider = new PseudonymizingLlmProvider(CreateProvider(providerType, providerId, handler), session);

        var tokens = await ReadAsync(provider, request);

        var body = handler.Bodies.ShouldHaveSingleItem();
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

        decoded.ShouldContain(text => text.Contains(annaToken, StringComparison.Ordinal));
        decoded.ShouldContain(text => text.Contains(DistillPrompt, StringComparison.Ordinal));
        string.Concat(tokens).ShouldBe($"Anna Meier wrote from {Mail}");
    }

    [TestCase(typeof(GenericOpenAICompatibleProvider), "ollama", false)]
    [TestCase(typeof(AnthropicProvider), "anthropic", true)]
    public async Task With_the_pass_through_session_the_values_are_on_the_wire(Type providerType, string providerId, bool anthropic)
    {
        var session = new PassThroughPseudonymSession();
        var request = BuildRequest(session);
        var handler = new RecordingSseHttpMessageHandler(Answer(anthropic, "plain", "plain"), ChunkSizeBytes);
        var provider = CreateProvider(providerType, providerId, handler);

        await ReadAsync(provider, request);

        var body = handler.Bodies.ShouldHaveSingleItem();
        var decoded = DecodedStrings(body);
        foreach (var value in ForbiddenAscii)
        {
            body.ShouldContain(value, Case.Insensitive, value);
        }

        decoded.ShouldContain(text => text.Contains("Müller", StringComparison.Ordinal));
    }

    [Test]
    public void The_old_assistant_answer_of_the_history_is_pseudonymised_like_every_other_message()
    {
        var session = new PseudonymSession(Dictionary);

        var request = BuildRequest(session);

        var old = request.ConversationHistory.Single(message => message.Role == "assistant");
        old.Content.ShouldNotContain("Müller");
        old.Content.ShouldNotContain("Hans");
        old.Content.ShouldContain("NAME-");
    }

    private static LLMProviderRequest BuildRequest(IPseudonymSession session)
    {
        var note = new AssistantNoteItem(
            Guid.Parse("12345678-1234-1234-1234-123456789012"), new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), MessagePlatform.Mail, Host,
            "Anna Meier", Mail, $"Call {Phone}", "Invoice question", $"Pay to {Iban}, see {Link}", false, "Reply", null, Importance, NoteKind.Request,
            "Owner asked", NoteState.Open, null);
        var results = ToolResultFormatter.Format([new ToolResultEntry("search_notes", session.PseudonymizeValues(note, distillAuthored: false)!.ToJsonString(), true)], 12000);
        return new LLMProviderRequest
        {
            ModelId = ModelId,
            SystemPrompt = DistillPrompt,
            Message = session.PseudonymizeText($"What did Anna Meier want? Her mail is {Mail}, phone {Phone}."),
            ConversationHistory =
            [
                new AssistantMessage { Role = "user", Content = session.PseudonymizeText("Show the notes of Anna Meier") },
                new AssistantMessage { Role = "assistant", Content = session.PseudonymizeText("Hans Müller wrote about an invoice from Anna Meier.") },
                new AssistantMessage { Role = "user", Content = results },
            ],
        };
    }

    private static ILLMProvider CreateProvider(Type providerType, string providerId, HttpMessageHandler handler)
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
            ApiVersion = AnthropicApiVersion,
            IsEnabled = true,
            RequiresApiKey = true,
        });
        return provider;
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

    private static List<string> DecodedStrings(string json)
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

    private static string Answer(bool anthropic, string nameToken, string mailToken)
    {
        var first = $"{nameToken[..3]}";
        var second = $"{nameToken[3..]} wrote from ";
        var third = $"{mailToken[..2]}";
        var fourth = mailToken[2..];
        string[] pieces = [first, second, third, fourth];
        return anthropic ? AnthropicBody(pieces) : OpenAiBody(pieces);
    }

    private static string OpenAiBody(string[] pieces) =>
        string.Concat(pieces.Select(piece => Data(new { choices = new[] { new { index = 0, delta = new { content = piece }, finish_reason = (string?)null } } })))
        + Data(new { choices = new[] { new { index = 0, delta = new { }, finish_reason = "stop" } } })
        + "data: [DONE]\n\n";

    private static string AnthropicBody(string[] pieces)
    {
        var lines = new List<string>
        {
            Event("message_start", new { type = "message_start", message = new { usage = new { input_tokens = 11, output_tokens = 1 } } }),
            Event("content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "text", text = string.Empty } }),
        };
        lines.AddRange(pieces.Select(piece => Event(
            "content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = piece } })));
        lines.Add(Event("content_block_stop", new { type = "content_block_stop", index = 0 }));
        lines.Add(Event("message_delta", new { type = "message_delta", delta = new { stop_reason = "end_turn" }, usage = new { output_tokens = 20 } }));
        lines.Add(Event("message_stop", new { type = "message_stop" }));
        return string.Concat(lines);
    }

    private static string Event(string name, object data) => $"event: {name}\n{Data(data).TrimEnd('\n')}\n\n";

    private static string Data(object data) => $"data: {JsonSerializer.Serialize(data)}\n\n";
}
