// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts the device authorisation for a new Discourse forum. A given name that is empty after cleaning, and a forum text that
/// <see cref="NetworkHostRule"/> does not reduce to a public host, are refused before anything is sent. Otherwise the normalised
/// host and the owner's choices go to <see cref="IDiscourseAuthorisation"/>, whose result is handed on unchanged. Log lines carry the
/// result kind only: never the forum, a name, a code or a link.
/// </summary>
/// <param name="authorisation">Starts the attempt</param>
/// <param name="logger">Logs the result kind</param>
public sealed class StartDiscourseAuthorisationCommandHandler(
    IDiscourseAuthorisation authorisation,
    ILogger<StartDiscourseAuthorisationCommandHandler> logger) : IRequestHandler<StartDiscourseAuthorisationCommand, DiscourseAuthorisationStart>
{
    public async Task<DiscourseAuthorisationStart> Handle(StartDiscourseAuthorisationCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        string? name = null;
        if (!string.IsNullOrWhiteSpace(input.DisplayName))
        {
            name = AccountDisplayNameRule.Normalize(input.DisplayName);
            if (name.Length == 0)
            {
                return NotStarted(StartDiscourseAuthorisationResult.InvalidName);
            }
        }

        if (NetworkHostRule.Normalize(input.Forum) is not { } host)
        {
            return NotStarted(StartDiscourseAuthorisationResult.InvalidForum);
        }

        var options = new DiscourseAuthorisationOptions(name, input.ProcessingMode, input.NotifyPreviewEnabled, input.IconKey);
        var start = await authorisation.StartAsync(host, options, null, null, cancellationToken);
        if (start.Result != StartDiscourseAuthorisationResult.Started)
        {
            logger.LogWarning("Discourse authorisation was not started: {Result}", start.Result);
        }

        return start;
    }

    private DiscourseAuthorisationStart NotStarted(StartDiscourseAuthorisationResult result)
    {
        logger.LogWarning("Discourse authorisation was not started: {Result}", result);
        return new DiscourseAuthorisationStart(result);
    }
}
