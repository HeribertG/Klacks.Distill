// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the owner's passkeys for the security page: label, added, last used. The credential id and the public key never leave the
/// repository.
/// </summary>
/// <param name="passkeys">Reads the passkeys</param>
public sealed class ListPasskeysQueryHandler(IOwnerPasskeyRepository passkeys)
    : IRequestHandler<ListPasskeysQuery, IReadOnlyList<PasskeyResource>>
{
    public async Task<IReadOnlyList<PasskeyResource>> Handle(ListPasskeysQuery request, CancellationToken cancellationToken) =>
        (await passkeys.ListAsync(cancellationToken))
            .Select(passkey => new PasskeyResource(passkey.Id, passkey.Label, passkey.CreatedUtc, passkey.LastUsedUtc, passkey.UntrustedUntilUtc))
            .ToList();
}
