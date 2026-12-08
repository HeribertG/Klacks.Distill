// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Vault;

/// <summary>
/// Makes the two secrets of the vault pairing and hashes them. A device token is <see cref="VaultDefaults.DeviceTokenPrefix"/> plus
/// <see cref="VaultDefaults.DeviceTokenRandomBytes"/> random bytes in Base64url without padding; a pairing code is
/// <see cref="VaultDefaults.PairingCodeLength"/> characters drawn uniformly from <see cref="VaultDefaults.PairingCodeAlphabet"/> by the
/// system generator, shown in two groups. Only hashes (lower-case hex SHA-256) are stored or compared. A code typed by the owner is
/// normalised (letter case, spaces and the group separator do not matter) and refused when it cannot be a code, before it is hashed.
/// </summary>
public static class VaultSecretGenerator
{
    private const string Base64UrlCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    private static readonly SearchValues<char> Base64UrlAlphabet = SearchValues.Create(Base64UrlCharacters);
    private static readonly SearchValues<char> CodeAlphabet = SearchValues.Create(VaultDefaults.PairingCodeAlphabet);

    public static readonly int TokenLength =
        VaultDefaults.DeviceTokenPrefix.Length + Base64Url.GetEncodedLength(VaultDefaults.DeviceTokenRandomBytes);

    public static VaultGeneratedToken NewDeviceToken()
    {
        var plainKey = VaultDefaults.DeviceTokenPrefix
            + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(VaultDefaults.DeviceTokenRandomBytes));
        return new VaultGeneratedToken(plainKey, Hash(plainKey));
    }

    public static string NewPairingCode()
    {
        var characters = new char[VaultDefaults.PairingCodeLength];
        for (var index = 0; index < characters.Length; index++)
        {
            characters[index] = VaultDefaults.PairingCodeAlphabet[RandomNumberGenerator.GetInt32(VaultDefaults.PairingCodeAlphabet.Length)];
        }

        return new string(characters);
    }

    /// <param name="code">A code of <see cref="VaultDefaults.PairingCodeLength"/> characters</param>
    public static string FormatPairingCode(string code) =>
        code[..VaultDefaults.PairingCodeGroupLength] + VaultDefaults.PairingCodeSeparator + code[VaultDefaults.PairingCodeGroupLength..];

    /// <param name="typed">What the owner typed into the extension</param>
    public static string? NormalizePairingCode(string? typed)
    {
        if (typed is null || typed.Length > VaultDefaults.PairingCodeInputLength)
        {
            return null;
        }

        var compact = new string(typed
            .Where(character => character != VaultDefaults.PairingCodeSeparator && !char.IsWhiteSpace(character))
            .Select(char.ToUpperInvariant)
            .ToArray());
        return compact.Length == VaultDefaults.PairingCodeLength && !compact.AsSpan().ContainsAnyExcept(CodeAlphabet) ? compact : null;
    }

    public static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <param name="candidate">A string that claims to be a device token</param>
    public static bool IsWellFormedToken(string candidate) =>
        candidate.Length == TokenLength
        && candidate.StartsWith(VaultDefaults.DeviceTokenPrefix, StringComparison.Ordinal)
        && !candidate.AsSpan(VaultDefaults.DeviceTokenPrefix.Length).ContainsAnyExcept(Base64UrlAlphabet);
}
