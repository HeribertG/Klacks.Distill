// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The runtime counterpart of <c>AssistantLogStatementGuardTests</c>: whole turns run through the real application (the controller,
/// the turn service, the real read skills over a seeded note, the pseudonymising decorator and a real provider class on a stub
/// handler), with a marker in the owner's message, the note's topic, gist, subject and sender name, a tool argument, the model's reply,
/// the body of a provider error and the message of an exception thrown by a provider. No captured log line, no logged exception text
/// and no formatted message holds any marker, also not the sender's name parts that the session masks. The capture must hold the
/// turn's own log lines (else the check proves nothing), and the same check must see a marker that is written to the log on purpose
/// (the negative sample).
/// </summary>
[TestFixture]
public class AssistantLogLeakTests
{
    private const string TurnsPath = "/api/assistant/turns";
    private const string JsonMediaType = "application/json";
    private const string ModelId = "test-model";
    private const string ApiKey = "test-key";
    private const string BaseUrl = "https://llm.example.test/v1/";
    private const string OwnerMarker = "ownermarker4a1c";
    private const string ArgumentMarker = "argmarker7d3e";
    private const string GistMarker = "gistmarker91bf";
    private const string SubjectMarker = "subjectmarker2e68";
    private const string ReplyMarker = "replymarker5c07";
    private const string ErrorBodyMarker = "errorbodymarker83aa";
    private const string ExceptionMarker = "exceptionmarker16d9";
    private const string SenderFirst = "Zorbel";
    private const string SenderLast = "Quenzik";
    private const string SenderName = SenderFirst + " " + SenderLast;
    private const string DoneEvent = "event: done";
    private const string ErrorEvent = "event: error";
    private const string Done = "data: [DONE]\n\n";
    private const int ChunkSizeBytes = 23;
    private const int NoteLifetimeDays = 90;
    private const int ImapPort = 993;
    private const int NoteImportance = 3;

    private static readonly string[] AllMarkers =
        [OwnerMarker, ArgumentMarker, GistMarker, SubjectMarker, ReplyMarker, ErrorBodyMarker, ExceptionMarker, SenderFirst, SenderLast];

    private readonly FakeAssistantLlmResolver _resolver = new();
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp() =>
        _factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IAssistantLlmResolver>();
            services.AddScoped<IAssistantLlmResolver>(_ => _resolver);
        });

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await SeedNoteAsync();
        _client = await _factory.CreateSignedInClientAsync();
        _factory.Logs.Clear();
    }

    [TearDown]
    public void TearDown() => _client.Dispose();

    [Test]
    public async Task A_turn_with_a_tool_call_over_a_real_note_logs_none_of_the_markers()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build([SenderName], [], []));
        var handler = new SequenceSseHttpMessageHandler([ToolRound(), AnswerRound()], ChunkSizeBytes);
        _resolver.Llm = new AssistantLlm(new PseudonymizingLlmProvider(RealProvider(handler), session), session, ModelId);

        var stream = await RunTurnAsync($"{OwnerMarker} what did {SenderName} write?");

        stream.ShouldContain(DoneEvent);
        stream.ShouldContain(ReplyMarker);
        stream.ShouldContain(SenderName);
        var toolRoundRequest = handler.Bodies[1];
        toolRoundRequest.ShouldContain(ArgumentMarker);
        toolRoundRequest.ShouldContain(GistMarker);
        toolRoundRequest.ShouldContain(SubjectMarker);
        toolRoundRequest.ShouldNotContain(SenderFirst);
        _factory.Logs.Messages.ShouldContain(message => message.Contains("Assistant skill", StringComparison.Ordinal));
        AssertTurnWasLogged();
        Leaks(_factory.Logs).ShouldBeEmpty();
    }

    [Test]
    public async Task A_turn_with_a_rejected_provider_request_logs_neither_the_error_body_nor_the_message()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build([SenderName], [], []));
        var handler = new StubHttpMessageHandler($"{{\"error\":{{\"message\":\"rejected {ErrorBodyMarker} {OwnerMarker}\"}}}}", HttpStatusCode.UnprocessableEntity);
        _resolver.Llm = new AssistantLlm(new PseudonymizingLlmProvider(RealProvider(handler), session), session, ModelId);

        var stream = await RunTurnAsync($"{OwnerMarker} what did {SenderName} write?");

        stream.ShouldContain(ErrorEvent);
        stream.ShouldContain(nameof(AssistantErrorCode.ProviderFailed));
        stream.ShouldNotContain(ErrorBodyMarker);
        AssertTurnWasLogged();
        Leaks(_factory.Logs).ShouldBeEmpty();
    }

    [Test]
    public async Task A_turn_whose_provider_throws_logs_neither_the_exception_message_nor_the_partial_reply()
    {
        _resolver.Llm = new AssistantLlm(
            new RoundScriptProvider([ReplyMarker, new InvalidOperationException($"{ExceptionMarker} {OwnerMarker}")]), new PassThroughPseudonymSession(), ModelId);

        var stream = await RunTurnAsync($"{OwnerMarker} what did {SenderName} write?");

        stream.ShouldContain(ErrorEvent);
        stream.ShouldNotContain(ExceptionMarker);
        AssertTurnWasLogged();
        Leaks(_factory.Logs).ShouldBeEmpty();
    }

    [Test]
    public async Task A_turn_with_a_tool_call_that_fails_logs_neither_its_arguments_nor_its_message()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build([SenderName], [], []));
        var script = new RoundScriptProvider(
            [ToolCall(AssistantSkillNames.GetNote, $"{{\"id\":\"{ArgumentMarker}\"}}")], [ToolCall("not_a_skill", $"{{\"text\":\"{OwnerMarker}\"}}")], [ReplyMarker]);
        _resolver.Llm = new AssistantLlm(new PseudonymizingLlmProvider(script, session), session, ModelId);

        var stream = await RunTurnAsync($"{OwnerMarker} what did {SenderName} write?");

        stream.ShouldContain(DoneEvent);
        AssertTurnWasLogged();
        Leaks(_factory.Logs).ShouldBeEmpty();
    }

    [Test]
    public async Task The_capture_holds_the_log_lines_of_a_turn_that_ran()
    {
        _resolver.Llm = new AssistantLlm(new RoundScriptProvider([ReplyMarker]), new PassThroughPseudonymSession(), ModelId);

        await RunTurnAsync(OwnerMarker);

        AssertTurnWasLogged();
    }

    [Test]
    public void The_check_detects_a_marker_in_a_log_line_and_in_an_exception()
    {
        var logger = _factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AssistantLogLeakTests");

        logger.LogInformation("The owner asked {Text}", OwnerMarker);
        logger.LogError(new InvalidOperationException(ExceptionMarker), "A turn failed");

        var leaks = Leaks(_factory.Logs);
        leaks.ShouldContain(line => line.Contains(OwnerMarker, StringComparison.OrdinalIgnoreCase));
        leaks.ShouldContain(line => line.Contains(ExceptionMarker, StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public void The_check_detects_a_masked_name_part_in_a_log_line()
    {
        var logger = _factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AssistantLogLeakTests");

        logger.LogInformation("Sender {Name}", SenderLast.ToUpperInvariant());

        Leaks(_factory.Logs).ShouldNotBeEmpty();
    }

    private void AssertTurnWasLogged()
    {
        _factory.Logs.Messages.ShouldContain(message => message.Contains("An assistant turn ended", StringComparison.Ordinal));
    }

    private static List<string> Leaks(LogCapture capture) =>
        capture.AllText.Where(text => AllMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase))).ToList();

    private async Task<string> RunTurnAsync(string message)
    {
        using var content = new StringContent(JsonSerializer.Serialize(new { message }), Encoding.UTF8, JsonMediaType);
        var response = await _client.PostAsync(TurnsPath, content);
        return await response.Content.ReadAsStringAsync();
    }

    private ILLMProvider RealProvider(HttpMessageHandler handler)
    {
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(_factory.Services, typeof(GenericOpenAICompatibleProvider), new HttpClient(handler));
        provider.Configure(new LLMProvider
        {
            ProviderId = "ollama", ProviderName = "ollama", ApiKey = ApiKey, BaseUrl = BaseUrl, IsEnabled = true, RequiresApiKey = true,
        });
        return provider;
    }

    private static string ToolRound() =>
        Data(Delta(new { content = "Looking it up." }, null))
        + Data(Delta(
            new
            {
                tool_calls = new[]
                {
                    new
                    {
                        index = 0, id = "call_1", type = "function",
                        function = new { name = AssistantSkillNames.SearchNotes, arguments = $"{{\"words\":\"{ArgumentMarker}\"}}" },
                    },
                },
            },
            null))
        + Data(Delta(new { }, "tool_calls"))
        + Done;

    private static string AnswerRound() =>
        Data(Delta(new { content = "NAME-0001 wrote " }, null))
        + Data(Delta(new { content = $"about {ReplyMarker}." }, null))
        + Data(Delta(new { }, "stop"))
        + Done;

    private static object Delta(object delta, string? finishReason) =>
        new { choices = new[] { new { index = 0, delta, finish_reason = finishReason } } };

    private static string Data(object data) => $"data: {JsonSerializer.Serialize(data)}\n\n";

    private static async Task SeedNoteAsync()
    {
        var now = DateTime.UtcNow;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mailbox", Host = "mail.example.test",
            Port = ImapPort, UseSsl = true, UserName = "owner", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = now,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
            SenderName = SenderName, SenderAddress = "sender@example.test", Subject = SubjectMarker, ReceivedUtc = now,
            State = ProcessingState.Distilled, CreatedUtc = now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = $"A matter about {ArgumentMarker}", Gist = $"The sender writes {GistMarker}",
            Importance = NoteImportance, Kind = NoteKind.Request, Reason = "A reason", Language = "en", CreatedUtc = now,
            ExpiresUtc = now.AddDays(NoteLifetimeDays), GistKind = NoteGistKind.Summary,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
    }
}
