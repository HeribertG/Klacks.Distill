// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Makes MCP token strings, checks their shape and hashes them. A token is the prefix <see cref="McpDefaults.TokenPrefix"/> plus
/// <see cref="McpDefaults.TokenRandomBytes"/> random bytes from the system generator in Base64url without padding. Only the hash
/// (lower-case hex SHA-256 of the whole string) is ever stored or looked up. <see cref="IsWellFormed"/> lets a caller refuse a string
/// that cannot be a token before it is hashed.
/// </summary>
public static class McpTokenGenerator
{
    private const string Base64UrlCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    private static readonly SearchValues<char> Base64UrlAlphabet = SearchValues.Create(Base64UrlCharacters);

    public static readonly int TokenLength = McpDefaults.TokenPrefix.Length + Base64Url.GetEncodedLength(McpDefaults.TokenRandomBytes);

    public static McpGeneratedToken Generate()
    {
        var plainKey = McpDefaults.TokenPrefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(McpDefaults.TokenRandomBytes));
        return new McpGeneratedToken(plainKey, Hash(plainKey), plainKey[^FieldLimits.McpDisplaySuffixLength..]);
    }

    public static string Hash(string plainKey) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plainKey)));

    /// <param name="candidate">A string that claims to be a token</param>
    public static bool IsWellFormed(string candidate) =>
        candidate.Length == TokenLength
        && candidate.StartsWith(McpDefaults.TokenPrefix, StringComparison.Ordinal)
        && candidate.AsSpan(McpDefaults.TokenPrefix.Length).ContainsAnyExcept(Base64UrlAlphabet) == false;
}
