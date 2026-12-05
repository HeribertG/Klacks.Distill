// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Gives a passkey a new label after <see cref="PasskeyRules.NormalizeLabel"/> accepted it. A label is the owner's own note and changes
/// no way in, so the rename needs no fresh sign-in.
/// </summary>
/// <param name="passkeys">Stores the label</param>
public sealed class RenamePasskeyCommandHandler(IOwnerPasskeyRepository passkeys) : IRequestHandler<RenamePasskeyCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(RenamePasskeyCommand request, CancellationToken cancellationToken)
    {
        if (PasskeyRules.NormalizeLabel(request.Label) is not { } label)
        {
            return new PasskeyOutcome(PasskeyResult.InvalidLabel);
        }

        return await passkeys.RenameAsync(request.Id, label, cancellationToken)
            ? new PasskeyOutcome(PasskeyResult.Done)
            : new PasskeyOutcome(PasskeyResult.NotFound);
    }
}
