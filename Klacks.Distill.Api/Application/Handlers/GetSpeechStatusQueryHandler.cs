// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells whether speech input can be used now. With the local engine (stored, or the default when nothing is stored) the health
/// route of the configured speech service is asked; with speech switched off the answer is
/// <see cref="SpeechFailureKind.NotConfigured"/> and nothing is asked. The engine of the answer is the one that applies.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
public sealed class GetSpeechStatusQueryHandler(ISpeechSettingsRepository repository, LocalSpeechTarget target, ILocalSttClient client)
    : IRequestHandler<GetSpeechStatusQuery, SpeechStatus>
{
    public async Task<SpeechStatus> Handle(GetSpeechStatusQuery request, CancellationToken cancellationToken)
    {
        var engine = target.Resolve(await repository.FindAsync(cancellationToken)).Engine;
        if (engine != SpeechEngine.LocalStt)
        {
            return new SpeechStatus(engine, false, SpeechFailureKind.NotConfigured);
        }

        var reason = await client.CheckHealthAsync(target.Address, cancellationToken);
        return new SpeechStatus(engine, reason is null, reason);
    }
}
