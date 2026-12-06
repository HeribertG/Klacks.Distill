// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Greeting;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The assistant. A turn is <c>POST /api/assistant/turns</c> with <c>{ "message": "..." }</c> (JSON only, otherwise 415; a body over
/// <see cref="AssistantRequestLimits.MaxBodyBytes"/> is 413, refused before it is read when the length says so and never read beyond
/// the limit); the answer is a server-sent event stream. A turn that cannot start is answered with a status and <c>{ "code": ... }</c>
/// before any stream: 400 InvalidRequest (a body that is no turn, an empty message, a message over the character limit), 409 TurnRunning,
/// 424 NoModel, 500 Internal. After the start every failure is an <c>error</c> event with a code; the text of an exception, of a provider
/// answer or of a message never reaches the client. The guard header and the session are checked before this code runs. The history is
/// <c>GET</c> (the thread within the retention time) and <c>DELETE</c> (all of it, 204). The start greeting is
/// <c>POST /api/assistant/welcome</c> with <c>{ "language": "de|en|fr|it", "sinceUtc"?: time }</c> (the same body rules as a turn): 200 with
/// the greeting, 204 when the owner switched it off, 400 InvalidRequest (a body that is no request, a language that is none of the
/// four, a time that is none); a missing model, the budget, a slow or wrong answer are no error but a template in the 200 answer.
/// </summary>
/// <param name="mediator">Dispatches the history queries and commands</param>
/// <param name="turns">Runs the turn</param>
/// <param name="greetings">Composes the start greeting</param>
/// <param name="logger">Receives the type of an exception that ended a stream, never its text</param>
[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(
    IMediator mediator, IAssistantTurnService turns, IStartGreetingService greetings, ILogger<AssistantController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions InputJson = new(JsonSerializerDefaults.Web);

    [HttpPost("turns")]
    [RequestSizeLimit(AssistantRequestLimits.MaxBodyBytes)]
    [NoFormValueProviders]
    public async Task<IActionResult> Turn(CancellationToken cancellationToken)
    {
        var (body, refusal) = await ReadBodyAsync(cancellationToken);
        if (body is null)
        {
            return refusal!;
        }

        var input = Read<AssistantTurnInput>(body);
        if (input is null)
        {
            return Refused(AssistantErrorCode.InvalidRequest);
        }

        try
        {
            var refused = await turns.RunAsync(new AssistantTurnRequest(input.Message, input.ConfirmsPendingId, input.Language), new SseWriter(Response), cancellationToken);
            return refused is { } code ? Refused(code) : new EmptyResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EmptyResult();
        }
        catch (Exception exception) when (Response.HasStarted)
        {
            logger.LogWarning("An assistant stream ended early: {ExceptionType}", exception.GetType().Name);
            return new EmptyResult();
        }
    }

    [HttpPost("welcome")]
    [RequestSizeLimit(AssistantRequestLimits.MaxBodyBytes)]
    [NoFormValueProviders]
    public async Task<IActionResult> Welcome(CancellationToken cancellationToken)
    {
        var (body, refusal) = await ReadBodyAsync(cancellationToken);
        if (body is null)
        {
            return refusal!;
        }

        var input = Read<StartGreetingRequest>(body);
        if (input?.Language is not { } language || !StartGreetingDefaults.LanguageNames.ContainsKey(language))
        {
            return Refused(AssistantErrorCode.InvalidRequest);
        }

        try
        {
            var greeting = await greetings.ComposeAsync(language, input.SinceUtc, cancellationToken);
            return greeting is null ? NoContent() : Ok(greeting);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EmptyResult();
        }
    }

    [HttpGet("history")]
    public Task<IReadOnlyList<AssistantHistoryItem>> History(CancellationToken cancellationToken) =>
        mediator.Send(new ListAssistantHistoryQuery(), cancellationToken);

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("history")]
    public async Task<IActionResult> ClearHistory(CancellationToken cancellationToken)
    {
        await mediator.Send(new ClearAssistantHistoryCommand(), cancellationToken);
        return NoContent();
    }

    private static bool IsJsonContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, System.Net.Mime.MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase);

    private async Task<(byte[]? Body, IActionResult? Refusal)> ReadBodyAsync(CancellationToken cancellationToken)
    {
        if (!IsJsonContentType(Request.ContentType))
        {
            return (null, StatusCode(StatusCodes.Status415UnsupportedMediaType));
        }

        if (Request.ContentLength > AssistantRequestLimits.MaxBodyBytes)
        {
            return (null, StatusCode(StatusCodes.Status413PayloadTooLarge));
        }

        var body = await BoundedBodyReader.ReadAsync(Request.Body, AssistantRequestLimits.MaxBodyBytes, cancellationToken);
        return body is null ? (null, StatusCode(StatusCodes.Status413PayloadTooLarge)) : (body, null);
    }

    private static T? Read<T>(byte[] body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, InputJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private ObjectResult Refused(AssistantErrorCode code) => StatusCode(
        code switch
        {
            AssistantErrorCode.InvalidRequest => StatusCodes.Status400BadRequest,
            AssistantErrorCode.TurnRunning => StatusCodes.Status409Conflict,
            AssistantErrorCode.NoModel => StatusCodes.Status424FailedDependency,
            _ => StatusCodes.Status500InternalServerError,
        },
        new AssistantErrorAnswer(code));
}
