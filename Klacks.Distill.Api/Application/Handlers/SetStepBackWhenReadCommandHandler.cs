// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the step-back switch of an account of any kind. Only that column is written; the notes keep their stored facts, so
/// switching back on restores the state at once (design D17). Nothing is logged.
/// </summary>
/// <param name="repository">Writes the switch</param>
public sealed class SetStepBackWhenReadCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<SetStepBackWhenReadCommand, SetStepBackWhenReadResult>
{
    public async Task<SetStepBackWhenReadResult> Handle(SetStepBackWhenReadCommand request, CancellationToken cancellationToken) =>
        await repository.SaveStepBackWhenReadAsync(request.AccountId, request.Enabled, cancellationToken)
            ? SetStepBackWhenReadResult.Changed
            : SetStepBackWhenReadResult.UnknownAccount;
}
