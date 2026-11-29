// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Reads the stored secret of a linked-device account: decrypts it and parses it; a secret that cannot be decrypted or parsed is no
/// secret.
/// </summary>
public static class LinkedDeviceSecretReader
{
    /// <summary>
    /// Decrypts and parses a protected linked-device secret.
    /// </summary>
    /// <param name="protector">Decrypts the stored secret</param>
    /// <param name="protectedSecret">The secret as stored on the account</param>
    /// <param name="secret">The parsed secret when this returns true</param>
    public static bool TryRead(ISecretProtector protector, string protectedSecret, [NotNullWhen(true)] out LinkedDeviceStoredSecret? secret)
    {
        secret = null;
        try
        {
            return LinkedDeviceStoredSecret.TryParse(protector.Unprotect(protectedSecret), out secret);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
