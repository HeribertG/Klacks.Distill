// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Reads the protected id key, or creates it (32 random bytes, protected with <see cref="ISecretProtector"/>) when none exists; a lost
/// creation race reads the winner's key. A stored value that cannot be unprotected or is not 32 bytes throws
/// <see cref="InvalidOperationException"/> with a fixed message: nothing of the stored value appears in it. Scoped.
/// </summary>
/// <param name="repository">The single key row</param>
/// <param name="protector">Protects and unprotects the key</param>
/// <param name="clock">Creation time of the row</param>
public sealed class LinkedDeviceIdKeyStore(ILinkedDeviceKeyRepository repository, ISecretProtector protector, IDistillClock clock)
    : ILinkedDeviceIdKeyStore
{
    private const string UnreadableMessage = "The stored linked-device id key cannot be read.";

    public async Task<byte[]> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.FindProtectedKeyAsync(cancellationToken);
        if (stored is null)
        {
            var created = protector.Protect(Convert.ToBase64String(RandomNumberGenerator.GetBytes(LinkedDeviceDefaults.IdKeyBytes)));
            stored = await repository.TryAddAsync(created, clock.UtcNow, cancellationToken)
                ? created
                : await repository.FindProtectedKeyAsync(cancellationToken)
                  ?? throw new InvalidOperationException(UnreadableMessage);
        }

        try
        {
            var key = Convert.FromBase64String(protector.Unprotect(stored));
            return key.Length == LinkedDeviceDefaults.IdKeyBytes ? key : throw new InvalidOperationException(UnreadableMessage);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            throw new InvalidOperationException(UnreadableMessage);
        }
    }
}
