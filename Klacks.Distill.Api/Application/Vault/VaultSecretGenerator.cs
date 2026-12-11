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
/// system generator, shown in two groups. Only hashes are stored or compared, as lower-case hex: of a token its SHA-256 (the token is
/// 256 random bits, so nothing can be guessed from the hash), of a pairing code its HMAC-SHA256 under <see cref="PairingCodeKey"/>
/// (<see cref="HashPairingCode(string)"/>). A code has only 40 bits, so a plain hash of it could be tried through by anyone who reads
/// the stored value; the key is drawn when the process starts, lives only in its memory and is never stored, so the stored value
/// alone tells nothing. A restart therefore ends a waiting code (it lives <see cref="VaultDefaults.PairingCodeLifetimeMinutes"/>
/// minutes at most): the owner creates a new one. A code typed by the owner is normalised (letter case, spaces and the group
/// separator do not matter) and refused when it cannot be a code, before it is hashed.
/// </summary>
public static class VaultSecretGenerator
{
    private const string Base64UrlCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    private static readonly SearchValues<char> Base64UrlAlphabet = SearchValues.Create(Base64UrlCharacters);
    private static readonly SearchValues<char> CodeAlphabet = SearchValues.Create(VaultDefaults.PairingCodeAlphabet);
    private static readonly byte[] PairingCodeKey = RandomNumberGenerator.GetBytes(HMACSHA256.HashSizeInBytes);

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

    /// <param name="code">A normalised pairing code</param>
    public static string HashPairingCode(string code) => HashPairingCode(PairingCodeKey, code);

    /// <param name="key">The key of the HMAC</param>
    /// <param name="code">A normalised pairing code</param>
    internal static string HashPairingCode(ReadOnlySpan<byte> key, string code) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(code)));

    /// <param name="candidate">A string that claims to be a device token</param>
    public static bool IsWellFormedToken(string candidate) =>
        candidate.Length == TokenLength
        && candidate.StartsWith(VaultDefaults.DeviceTokenPrefix, StringComparison.Ordinal)
        && !candidate.AsSpan(VaultDefaults.DeviceTokenPrefix.Length).ContainsAnyExcept(Base64UrlAlphabet);
}
