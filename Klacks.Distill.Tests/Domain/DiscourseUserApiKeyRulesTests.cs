// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class DiscourseUserApiKeyRulesTests
{
    private const string Hex32 = "0123456789abcdef0123456789abcdef";
    private const string Hex64 = Hex32 + Hex32;

    [Test]
    public void A_key_is_32_lowercase_hex()
    {
        DiscourseUserApiKeyRules.IsKey(Hex32).ShouldBeTrue();

        foreach (var refused in new[] { Hex32.ToUpperInvariant(), Hex32[..31], Hex32 + "a", "g" + Hex32[1..], Hex32 + "\n", " " + Hex32[1..], string.Empty })
        {
            DiscourseUserApiKeyRules.IsKey(refused).ShouldBeFalse(refused);
        }

        DiscourseUserApiKeyRules.IsKey(null).ShouldBeFalse();
    }

    [Test]
    public void A_client_id_has_the_shape_of_a_key()
    {
        DiscourseUserApiKeyRules.IsClientId(Guid.NewGuid().ToString("N")).ShouldBeTrue();
        DiscourseUserApiKeyRules.IsClientId(Guid.NewGuid().ToString()).ShouldBeFalse();
        DiscourseUserApiKeyRules.IsClientId(Hex32.ToUpperInvariant()).ShouldBeFalse();
        DiscourseUserApiKeyRules.IsClientId(null).ShouldBeFalse();
    }

    [Test]
    public void A_user_code_uses_the_discourse_alphabet()
    {
        DiscourseUserApiKeyRules.IsUserCode("ABCD-2345").ShouldBeTrue();
        DiscourseUserApiKeyRules.IsUserCode("ZZ99-HJKN").ShouldBeTrue();

        foreach (var refused in new[] { "ABCI-2345", "ABCO-2345", "ABC0-2345", "ABC1-2345", "abcd-2345", "ABCD2345", "ABCD-234", "ABCD-23456", "ABCD-2345\n", "ABCD_2345" })
        {
            DiscourseUserApiKeyRules.IsUserCode(refused).ShouldBeFalse(refused);
        }

        DiscourseUserApiKeyRules.IsUserCode(null).ShouldBeFalse();
    }

    [Test]
    public void A_request_token_is_8_url_safe_characters()
    {
        DiscourseUserApiKeyRules.IsRequestToken("aZ09-_xY").ShouldBeTrue();

        foreach (var refused in new[] { "aZ09-_x", "aZ09-_xYz", "aZ09-_x/", "aZ09-_x=", "aZ09+_xY", "aZ09-_x\n", string.Empty })
        {
            DiscourseUserApiKeyRules.IsRequestToken(refused).ShouldBeFalse(refused);
        }

        DiscourseUserApiKeyRules.IsRequestToken(null).ShouldBeFalse();
    }

    [Test]
    public void A_device_code_is_64_lowercase_hex()
    {
        DiscourseUserApiKeyRules.IsDeviceCode(Hex64).ShouldBeTrue();

        foreach (var refused in new[] { Hex64.ToUpperInvariant(), Hex64[..63], Hex64 + "a", Hex32, "g" + Hex64[1..], Hex64 + "\n" })
        {
            DiscourseUserApiKeyRules.IsDeviceCode(refused).ShouldBeFalse(refused);
        }

        DiscourseUserApiKeyRules.IsDeviceCode(null).ShouldBeFalse();
    }
}
