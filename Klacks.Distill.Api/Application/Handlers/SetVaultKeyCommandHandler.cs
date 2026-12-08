// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the wrapped vault key. Parameters outside <see cref="VaultKdfRule"/>, a nonce that is not
/// <see cref="VaultDefaults.IvBytes"/> bytes, a wrapped key that is not <see cref="VaultDefaults.WrappedKeyBytes"/> bytes or a negative
/// expected version are refused before anything is stored. Otherwise the key is written only over the expected key version, which then
/// rises by exactly one; when another browser changed the key first, the answer is a version conflict.
/// </summary>
/// <param name="vaults">Writes the key by a conditional update</param>
/// <param name="time">Names the time of the change</param>
public sealed class SetVaultKeyCommandHandler(IChannelVaultRepository vaults, TimeProvider time)
    : IRequestHandler<SetVaultKeyCommand, SetVaultKeyResult>
{
    public async Task<SetVaultKeyResult> Handle(SetVaultKeyCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (input.ExpectedKeyVersion < 0
            || input.Kdf is not { } kdf
            || !VaultKdfRule.IsAllowed(kdf.Algorithm, kdf.Iterations, kdf.Salt)
            || input.WrapIv is not { Length: VaultDefaults.IvBytes } wrapIv
            || input.WrappedKey is not { Length: VaultDefaults.WrappedKeyBytes } wrappedKey)
        {
            return SetVaultKeyResult.ParametersInvalid;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await vaults.EnsureAsync(now, cancellationToken);
        var stored = await vaults.SetKeyAsync(
            input.ExpectedKeyVersion, kdf.Iterations, kdf.Salt, wrapIv, wrappedKey, now, cancellationToken);
        return stored ? SetVaultKeyResult.Stored : SetVaultKeyResult.VersionConflict;
    }
}
