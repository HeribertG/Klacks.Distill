// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The MCP token generator: the prefix, the length and alphabet of the Base64url part, distinct values, the hash as lower-case hex
/// SHA-256 of the whole string, the suffix as its last four characters, and a string form that leaves the plain key out.
/// </summary>
[TestFixture]
public class McpTokenGeneratorTests
{
    private const int Samples = 1000;
    private const int Base64UrlLengthOf32Bytes = 43;
    private const int HexLengthOfSha256 = 64;

    [Test]
    public void A_token_has_the_prefix_and_a_base64url_body_of_the_expected_length()
    {
        var token = McpTokenGenerator.Generate();

        token.PlainKey.ShouldStartWith(McpDefaults.TokenPrefix);
        var body = token.PlainKey[McpDefaults.TokenPrefix.Length..];
        body.Length.ShouldBe(Base64UrlLengthOf32Bytes);
        body.ShouldAllBe(character => char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_');
    }

    [Test]
    public void A_thousand_tokens_are_all_distinct()
    {
        Enumerable.Range(0, Samples).Select(_ => McpTokenGenerator.Generate().PlainKey).Distinct().Count().ShouldBe(Samples);
    }

    [Test]
    public void The_hash_is_the_lower_case_hex_sha256_of_the_whole_string()
    {
        var token = McpTokenGenerator.Generate();

        token.Hash.Length.ShouldBe(HexLengthOfSha256);
        token.Hash.ShouldBe(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.PlainKey))).ToLowerInvariant());
        McpTokenGenerator.Hash(token.PlainKey).ShouldBe(token.Hash);
    }

    [Test]
    public void The_suffix_is_the_last_four_characters()
    {
        var token = McpTokenGenerator.Generate();

        token.DisplaySuffix.Length.ShouldBe(FieldLimits.McpDisplaySuffixLength);
        token.PlainKey.ShouldEndWith(token.DisplaySuffix);
    }

    [Test]
    public void The_string_form_leaves_out_the_plain_key_and_the_hash()
    {
        var token = McpTokenGenerator.Generate();

        var text = token.ToString();

        text.ShouldNotContain(token.PlainKey);
        text.ShouldNotContain(token.Hash);
    }
}
