// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// Decrypts and checks the key payload a Discourse forum hands out at the end of the device flow: base64 (white space, such as Ruby's
/// line break every 60 characters, is ignored) of an RSA cipher with OAEP padding (SHA-1 and MGF1-SHA-1, OpenSSL's default for
/// <c>oaep</c>) of a JSON object. The key is returned only when the object names a key of the user API key shape, a nonce equal to
/// ours (compared in fixed time) and the protocol version <see cref="DiscourseDefaults.MinAuthApiVersion"/>. A payload longer than
/// <see cref="MaxPayloadChars"/> is refused before decrypting; anything that fails (base64, decryption, JSON deeper than
/// <see cref="MaxPayloadDepth"/>, any check) gives null and never an exception. The decrypted bytes are zeroed after use.
/// </summary>
internal static class DiscourseKeyPayload
{
    private const int MaxPayloadChars = 4096;
    private const int MaxPayloadDepth = 4;
    private const string KeyProperty = "key";
    private const string NonceProperty = "nonce";
    private const string ApiProperty = "api";

    /// <param name="privateKey">The attempt's RSA private key</param>
    /// <param name="payload">The base64 payload of the forum</param>
    /// <param name="expectedNonce">The nonce the attempt sent</param>
    /// <returns>The plain user API key, or null</returns>
    internal static string? DecryptKey(RSA privateKey, string payload, string expectedNonce)
    {
        if (payload.Length > MaxPayloadChars)
        {
            return null;
        }

        var compact = string.Concat(payload.Where(character => !char.IsWhiteSpace(character)));
        var cipher = new byte[compact.Length];
        if (compact.Length == 0 || !Convert.TryFromBase64String(compact, cipher, out var cipherLength))
        {
            return null;
        }

        byte[] plain;
        try
        {
            plain = privateKey.Decrypt(cipher.AsSpan(0, cipherLength).ToArray(), RSAEncryptionPadding.OaepSHA1);
        }
        catch (CryptographicException)
        {
            return null;
        }

        try
        {
            return KeyOf(plain, expectedNonce);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static string? KeyOf(byte[] plain, string expectedNonce)
    {
        try
        {
            using var document = JsonDocument.Parse(plain, new JsonDocumentOptions { MaxDepth = MaxPayloadDepth });
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty(KeyProperty, out var key) && key.ValueKind == JsonValueKind.String
                && DiscourseUserApiKeyRules.IsKey(key.GetString())
                && root.TryGetProperty(NonceProperty, out var nonce) && nonce.ValueKind == JsonValueKind.String
                && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(nonce.GetString()!), Encoding.UTF8.GetBytes(expectedNonce))
                && root.TryGetProperty(ApiProperty, out var api) && api.ValueKind == JsonValueKind.Number
                && api.TryGetInt32(out var version) && version == DiscourseDefaults.MinAuthApiVersion
                    ? key.GetString()
                    : null;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
