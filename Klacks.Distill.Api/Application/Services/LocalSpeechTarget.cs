// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides at call time whether the stored speech settings may be used to reach the local speech service, so a row written around the
/// save handler (a database edit, the restore of an old backup) can never send audio or spoken text to an address the endpoint rule
/// would refuse: the engine must be the local one, an address must be stored and pass <see cref="LlmProviderEndpointRule"/> with a key
/// required (https anywhere; plain http to this machine only). The key is decrypted only for the call.
/// </summary>
internal static class LocalSpeechTarget
{
    /// <param name="settings">The stored row; null when nothing is stored</param>
    internal static bool IsUsable(SpeechSetting? settings) =>
        settings is { Engine: SpeechEngine.LocalStt, LocalSttUrl: { Length: > 0 } address }
        && LlmProviderEndpointRule.IsAllowed(address, requiresApiKey: true, hasApiKey: !string.IsNullOrEmpty(settings.ProtectedApiKey));

    /// <param name="settings">The stored row</param>
    /// <param name="protector">Decrypts the key</param>
    /// <param name="apiKey">The decrypted key; null when none is stored</param>
    /// <returns>False when a stored key cannot be decrypted (the owner enters it again)</returns>
    internal static bool TryReadKey(SpeechSetting settings, ISecretProtector protector, out string? apiKey)
    {
        apiKey = null;
        if (string.IsNullOrEmpty(settings.ProtectedApiKey))
        {
            return true;
        }

        try
        {
            apiKey = protector.Unprotect(settings.ProtectedApiKey);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
