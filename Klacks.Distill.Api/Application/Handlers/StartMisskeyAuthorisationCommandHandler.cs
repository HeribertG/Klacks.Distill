// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts the MiAuth authorisation for a new Misskey server. A given name that is empty after cleaning, and a server text that
/// <see cref="NetworkHostRule"/> does not reduce to a public host, are refused before anything is sent. Otherwise the normalised
/// host and the owner's choices go to <see cref="IMisskeyAuthorisation"/>, whose result is handed on unchanged. Log lines carry the
/// result kind only: never the server, a name or the consent address.
/// </summary>
/// <param name="authorisation">Starts the attempt</param>
/// <param name="logger">Logs the result kind</param>
public sealed class StartMisskeyAuthorisationCommandHandler(
    IMisskeyAuthorisation authorisation,
    ILogger<StartMisskeyAuthorisationCommandHandler> logger) : IRequestHandler<StartMisskeyAuthorisationCommand, MisskeyAuthorisationStart>
{
    public async Task<MisskeyAuthorisationStart> Handle(StartMisskeyAuthorisationCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        string? name = null;
        if (!string.IsNullOrWhiteSpace(input.DisplayName))
        {
            name = AccountDisplayNameRule.Normalize(input.DisplayName);
            if (name.Length == 0)
            {
                return NotStarted(StartMisskeyAuthorisationResult.InvalidName);
            }
        }

        if (NetworkHostRule.Normalize(input.Server) is not { } host)
        {
            return NotStarted(StartMisskeyAuthorisationResult.InvalidServer);
        }

        var options = new MisskeyAuthorisationOptions(name, input.ProcessingMode, input.NotifyPreviewEnabled, input.IconKey);
        var start = await authorisation.StartAsync(host, options, null, cancellationToken);
        if (start.Result != StartMisskeyAuthorisationResult.Started)
        {
            logger.LogWarning("Misskey authorisation was not started: {Result}", start.Result);
        }

        return start;
    }

    private MisskeyAuthorisationStart NotStarted(StartMisskeyAuthorisationResult result)
    {
        logger.LogWarning("Misskey authorisation was not started: {Result}", result);
        return new MisskeyAuthorisationStart(result);
    }
}
