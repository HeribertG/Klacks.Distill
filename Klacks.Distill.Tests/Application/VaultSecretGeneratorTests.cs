// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The vault secret generator: the device token (prefix, Base64url body, distinct values, well-formed check), the hash as lower-case hex
/// SHA-256, the pairing code (alphabet, length, group format), its keyed hash (HMAC-SHA256 under a key of the process) and the
/// normalisation of a code the owner typed.
/// </summary>
[TestFixture]
public sealed class VaultSecretGeneratorTests
{
    private const int Samples = 1000;
    private const int Base64UrlLengthOf32Bytes = 43;
    private const int HexLengthOfSha256 = 64;
    private const string FormattedCode = "ABCD-EFGH";
    private const string CompactCode = "ABCDEFGH";

    [Test]
    public void A_token_is_the_prefix_and_a_base64url_body_of_the_expected_length_and_is_well_formed()
    {
        var token = VaultSecretGenerator.NewDeviceToken();

        token.PlainKey.ShouldStartWith(VaultDefaults.DeviceTokenPrefix);
        var body = token.PlainKey[VaultDefaults.DeviceTokenPrefix.Length..];
        body.Length.ShouldBe(Base64UrlLengthOf32Bytes);
        body.ShouldAllBe(character => char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_');
        VaultSecretGenerator.IsWellFormedToken(token.PlainKey).ShouldBeTrue();
        token.PlainKey.Length.ShouldBe(VaultSecretGenerator.TokenLength);
    }

    [Test]
    public void A_thousand_tokens_are_all_distinct()
    {
        Enumerable.Range(0, Samples).Select(_ => VaultSecretGenerator.NewDeviceToken().PlainKey).Distinct().Count().ShouldBe(Samples);
    }

    [Test]
    public void The_hash_is_the_lower_case_hex_sha256_of_the_whole_string_and_is_stable()
    {
        var token = VaultSecretGenerator.NewDeviceToken();

        token.Hash.Length.ShouldBe(HexLengthOfSha256);
        token.Hash.ShouldBe(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.PlainKey))).ToLowerInvariant());
        VaultSecretGenerator.Hash(token.PlainKey).ShouldBe(token.Hash);
        VaultSecretGenerator.Hash(token.PlainKey).ShouldBe(VaultSecretGenerator.Hash(token.PlainKey));
    }

    [Test]
    public void A_pairing_code_is_hashed_with_a_key_so_the_stored_value_is_not_its_plain_sha256()
    {
        var keyed = VaultSecretGenerator.HashPairingCode(CompactCode);

        keyed.Length.ShouldBe(HexLengthOfSha256);
        keyed.ShouldBe(keyed.ToLowerInvariant());
        keyed.ShouldNotBe(VaultSecretGenerator.Hash(CompactCode));
        VaultSecretGenerator.HashPairingCode(CompactCode).ShouldBe(keyed);
        VaultSecretGenerator.HashPairingCode("ABCDEFGJ").ShouldNotBe(keyed);
    }

    [Test]
    public void The_pairing_code_hash_is_hmac_sha256_under_the_key_and_another_key_gives_another_value()
    {
        var key = RandomNumberGenerator.GetBytes(HMACSHA256.HashSizeInBytes);
        var otherKey = RandomNumberGenerator.GetBytes(HMACSHA256.HashSizeInBytes);

        var hash = VaultSecretGenerator.HashPairingCode(key, CompactCode);

        hash.ShouldBe(Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(CompactCode))).ToLowerInvariant());
        VaultSecretGenerator.HashPairingCode(otherKey, CompactCode).ShouldNotBe(hash);
    }

    [Test]
    public void A_token_string_form_leaves_the_plain_key_out()
    {
        var token = VaultSecretGenerator.NewDeviceToken();

        token.ToString().ShouldNotContain(token.PlainKey);
        token.ToString().ShouldNotContain(token.Hash);
    }

    [Test]
    public void A_pairing_code_has_eight_characters_from_the_alphabet()
    {
        for (var sample = 0; sample < Samples; sample++)
        {
            var code = VaultSecretGenerator.NewPairingCode();

            code.Length.ShouldBe(VaultDefaults.PairingCodeLength);
            code.ShouldAllBe(character => VaultDefaults.PairingCodeAlphabet.Contains(character));
        }
    }

    [Test]
    public void Pairing_codes_differ()
    {
        Enumerable.Range(0, Samples).Select(_ => VaultSecretGenerator.NewPairingCode()).Distinct().Count().ShouldBeGreaterThan(Samples - 5);
    }

    [Test]
    public void A_pairing_code_is_shown_in_two_groups() =>
        VaultSecretGenerator.FormatPairingCode(CompactCode).ShouldBe(FormattedCode);

    [TestCase(" abcd-efgh ", CompactCode)]
    [TestCase("abcdefgh", CompactCode)]
    [TestCase("AB CD-EF GH", CompactCode)]
    [TestCase(FormattedCode, CompactCode)]
    [TestCase("ABCD-EFGI", null)]
    [TestCase("ABCD-EFGL", null)]
    [TestCase("ABCD-EFGO", null)]
    [TestCase("ABCD-EFGU", null)]
    [TestCase("ABC", null)]
    [TestCase("ABCD-EFGHJ", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void A_typed_code_is_normalised_or_refused(string? typed, string? expected) =>
        VaultSecretGenerator.NormalizePairingCode(typed).ShouldBe(expected);

    [Test]
    public void A_typed_text_longer_than_the_input_limit_is_refused()
    {
        var tooLong = new string('A', VaultDefaults.PairingCodeInputLength + 1);

        VaultSecretGenerator.NormalizePairingCode(tooLong).ShouldBeNull();
    }

    [Test]
    public void A_generated_code_survives_formatting_and_normalising()
    {
        var code = VaultSecretGenerator.NewPairingCode();

        VaultSecretGenerator.NormalizePairingCode(VaultSecretGenerator.FormatPairingCode(code)).ShouldBe(code);
    }

    [Test]
    public void A_well_formed_check_refuses_a_wrong_prefix_a_wrong_length_and_characters_outside_base64url()
    {
        var valid = VaultSecretGenerator.NewDeviceToken().PlainKey;

        VaultSecretGenerator.IsWellFormedToken(valid).ShouldBeTrue();
        VaultSecretGenerator.IsWellFormedToken("distill_mcp_" + valid[VaultDefaults.DeviceTokenPrefix.Length..]).ShouldBeFalse();
        VaultSecretGenerator.IsWellFormedToken(valid + "a").ShouldBeFalse();
        VaultSecretGenerator.IsWellFormedToken(valid[..^1]).ShouldBeFalse();
        VaultSecretGenerator.IsWellFormedToken(valid[..^1] + "+").ShouldBeFalse();
        VaultSecretGenerator.IsWellFormedToken(valid[..^1] + "/").ShouldBeFalse();
        VaultSecretGenerator.IsWellFormedToken(string.Empty).ShouldBeFalse();
    }
}
