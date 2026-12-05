// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The authenticator code against the SHA-1 test vectors of RFC 6238 (appendix B, eight digits, and their last six as Distill uses
/// them), the window of one step before and after, refusal outside it, refusal of a step at or before the last accepted one, the
/// typed form, Base32 and the otpauth address.
/// </summary>
[TestFixture]
public class TotpTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [TestCase(59L, "94287082")]
    [TestCase(1111111109L, "07081804")]
    [TestCase(1111111111L, "14050471")]
    [TestCase(1234567890L, "89005924")]
    [TestCase(2000000000L, "69279037")]
    [TestCase(20000000000L, "65353130")]
    public void The_codes_match_the_sha1_vectors_of_rfc_6238(long unixSeconds, string expected)
    {
        var step = Totp.StepAt(DateTime.UnixEpoch.AddSeconds(unixSeconds));

        Totp.Code(RfcSecret, step, 8).ShouldBe(expected);
        Totp.Code(RfcSecret, step).ShouldBe(expected[2..]);
    }

    [Test]
    public void A_code_of_the_step_before_or_after_is_accepted_and_one_two_steps_away_is_not()
    {
        var now = DateTime.UnixEpoch.AddSeconds(1234567890);
        var step = Totp.StepAt(now);

        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step), now, null).ShouldBe(step);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 1), now, null).ShouldBe(step - 1);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step + 1), now, null).ShouldBe(step + 1);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 2), now, null).ShouldBeNull();
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step + 2), now, null).ShouldBeNull();
    }

    [Test]
    public void A_code_of_a_step_at_or_before_the_last_accepted_one_is_refused()
    {
        var now = DateTime.UnixEpoch.AddSeconds(1234567890);
        var step = Totp.StepAt(now);
        var code = Totp.Code(RfcSecret, step);

        Totp.Match(RfcSecret, code, now, step).ShouldBeNull();
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 1), now, step - 1).ShouldBeNull();
        Totp.Match(RfcSecret, code, now, step - 1).ShouldBe(step);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step + 1), now, step).ShouldBe(step + 1);
    }

    [Test]
    public void The_step_changes_exactly_at_the_thirty_second_boundary()
    {
        Totp.StepAt(DateTime.UnixEpoch.AddSeconds(59)).ShouldBe(1);
        Totp.StepAt(DateTime.UnixEpoch.AddSeconds(60)).ShouldBe(2);
        Totp.StepAt(DateTime.UnixEpoch.AddSeconds(60).AddTicks(-1)).ShouldBe(1);
    }

    [TestCase("123 456", "123456")]
    [TestCase(" 012345 ", "012345")]
    [TestCase("12345", null)]
    [TestCase("1234567", null)]
    [TestCase("12a456", null)]
    [TestCase("١٢٣٤٥٦", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    [TestCase("1 2 3 4 5 6 7 8 9", null)]
    public void A_typed_code_is_six_ascii_digits_with_spaces_allowed(string? typed, string? expected) =>
        Totp.Normalize(typed).ShouldBe(expected);

    [Test]
    public void A_wrong_code_never_matches()
    {
        var now = DateTime.UnixEpoch.AddSeconds(1234567890);
        var right = Totp.Code(RfcSecret, Totp.StepAt(now));
        var wrong = right == "000000" ? "000001" : "000000";

        Totp.Match(RfcSecret, wrong, now, null).ShouldBeNull();
        Totp.Match(RfcSecret, null, now, null).ShouldBeNull();
    }

    [Test]
    public void Base32_round_trips_and_matches_rfc_4648()
    {
        Base32.Encode(Encoding.ASCII.GetBytes("foobar")).ShouldBe("MZXW6YTBOI");
        Base32.Encode(RfcSecret).ShouldBe("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ");
        Base32.TryDecode("gezd gnbv gy3t qojq gezd gnbv gy3t qojq", out var decoded).ShouldBeTrue();
        decoded.ShouldBe(RfcSecret);
        Base32.TryDecode("MZXW6YTBOI======", out var padded).ShouldBeTrue();
        Encoding.ASCII.GetString(padded).ShouldBe("foobar");
        Base32.TryDecode("MZXW1", out _).ShouldBeFalse();
    }

    [Test]
    public void A_new_secret_has_twenty_random_bytes()
    {
        var first = Totp.NewSecret();

        first.Length.ShouldBe(TotpDefaults.SecretBytes);
        Totp.NewSecret().ShouldNotBe(first);
    }

    [Test]
    public void The_otpauth_address_names_issuer_secret_and_parameters()
    {
        Totp.OtpAuthUri("GEZDGNBV").ShouldBe(
            "otpauth://totp/Distill:owner?secret=GEZDGNBV&issuer=Distill&algorithm=SHA1&digits=6&period=30");
    }
}
