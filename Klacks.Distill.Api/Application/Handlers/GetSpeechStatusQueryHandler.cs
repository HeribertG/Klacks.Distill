// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells whether speech input can be used now. Only the local engine with a stored address is asked (its health route, without any
/// key, so a ready service does not prove that the stored key is right); every other state is
/// <see cref="SpeechFailureKind.NotConfigured"/>. The engine of the answer is the stored one.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="client">Talks to the local speech service</param>
public sealed class GetSpeechStatusQueryHandler(ISpeechSettingsRepository repository, ILocalSttClient client)
    : IRequestHandler<GetSpeechStatusQuery, SpeechStatus>
{
    public async Task<SpeechStatus> Handle(GetSpeechStatusQuery request, CancellationToken cancellationToken)
    {
        var settings = await repository.FindAsync(cancellationToken);
        var engine = settings?.Engine ?? SpeechEngine.None;
        if (settings is null || engine != SpeechEngine.LocalStt || string.IsNullOrEmpty(settings.LocalSttUrl))
        {
            return new SpeechStatus(engine, false, SpeechFailureKind.NotConfigured);
        }

        var reason = await client.CheckHealthAsync(settings.LocalSttUrl, cancellationToken);
        return new SpeechStatus(engine, reason is null, reason);
    }
}
