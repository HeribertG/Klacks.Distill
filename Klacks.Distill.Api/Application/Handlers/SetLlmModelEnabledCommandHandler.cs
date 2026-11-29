// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Switches a model on or off by the owner's hand, in one statement and without a test call. The default model cannot be switched off
/// (also not when a parallel default switch made it the default first). The model is then the owner's: the model update never tests,
/// enables or disables it again. A model of a disabled provider may be switched on; it is still not used until its provider is enabled.
/// </summary>
/// <param name="repository">Switches the model</param>
public sealed class SetLlmModelEnabledCommandHandler(ILlmSettingsRepository repository)
    : IRequestHandler<SetLlmModelEnabledCommand, SetLlmModelEnabledResult>
{
    public async Task<SetLlmModelEnabledResult> Handle(SetLlmModelEnabledCommand request, CancellationToken cancellationToken)
    {
        if (await repository.SetModelEnabledByOwnerAsync(request.ModelId, request.IsEnabled, cancellationToken))
        {
            return SetLlmModelEnabledResult.Done;
        }

        return await repository.FindModelAsync(request.ModelId, cancellationToken) is null
            ? SetLlmModelEnabledResult.UnknownModel
            : SetLlmModelEnabledResult.IsDefault;
    }
}
