// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Time-based one-time codes of RFC 6238 (HOTP of RFC 4226 with HMAC-SHA-1 over the number of <see cref="TotpDefaults.StepSeconds"/>-second
/// steps since the Unix epoch). <see cref="Match"/> is the one rule for a typed code: it is compared, in constant time, with the code of
/// every step within <see cref="TotpDefaults.AllowedDriftSteps"/> of the current step, and a step at or before the last accepted one never
/// matches, so a code cannot be used twice. The caller stores the matched step (atomically, so two parallel uses of one code cannot both
/// pass). A typed code may hold spaces; anything but <see cref="TotpDefaults.Digits"/> digits never matches.
/// </summary>
public static class Totp
{
    private const int DynamicOffsetMask = 0x0F;
    private const int SignBitMask = 0x7FFFFFFF;
    private const int Decimal = 10;

    /// <param name="utc">The moment</param>
    /// <returns>The number of whole steps since the Unix epoch</returns>
    public static long StepAt(DateTime utc) =>
        (long)Math.Floor((utc - DateTime.UnixEpoch).TotalSeconds / TotpDefaults.StepSeconds);

    /// <param name="secret">The shared secret</param>
    /// <param name="step">The time step</param>
    /// <param name="digits">How many digits the code has</param>
    public static string Code(ReadOnlySpan<byte> secret, long step, int digits = TotpDefaults.Digits)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[^1] & DynamicOffsetMask;
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.Slice(offset, sizeof(int))) & SignBitMask;
        var modulus = 1;
        for (var digit = 0; digit < digits; digit++)
        {
            modulus *= Decimal;
        }

        return (value % modulus).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
    }

    /// <param name="secret">The shared secret</param>
    /// <param name="typed">The code as typed (spaces allowed)</param>
    /// <param name="nowUtc">The moment of the check</param>
    /// <param name="lastAcceptedStep">The last step a code was accepted for, or null when none was</param>
    /// <returns>The matching step, or null when the code matches no step that may still be used</returns>
    public static long? Match(ReadOnlySpan<byte> secret, string? typed, DateTime nowUtc, long? lastAcceptedStep)
    {
        var code = Normalize(typed);
        if (code is null)
        {
            return null;
        }

        var typedBytes = Encoding.ASCII.GetBytes(code);
        var current = StepAt(nowUtc);
        long? matched = null;
        for (var step = current - TotpDefaults.AllowedDriftSteps; step <= current + TotpDefaults.AllowedDriftSteps; step++)
        {
            var expected = Encoding.ASCII.GetBytes(Code(secret, step));
            var equal = CryptographicOperations.FixedTimeEquals(expected, typedBytes);
            if (equal && (lastAcceptedStep is null || step > lastAcceptedStep) && matched is null)
            {
                matched = step;
            }
        }

        return matched;
    }

    /// <param name="typed">The code as typed</param>
    /// <returns>The digits without spaces, or null when it is not exactly <see cref="TotpDefaults.Digits"/> digits</returns>
    public static string? Normalize(string? typed)
    {
        if (typed is null || typed.Length > TotpDefaults.InputLength)
        {
            return null;
        }

        var code = string.Concat(typed.Where(character => !char.IsWhiteSpace(character)));
        return code.Length == TotpDefaults.Digits && code.All(char.IsAsciiDigit) ? code : null;
    }

    /// <summary>A new random secret of <see cref="TotpDefaults.SecretBytes"/> bytes.</summary>
    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(TotpDefaults.SecretBytes);

    /// <summary>
    /// The <c>otpauth://totp/</c> address an authenticator app reads from the QR code: issuer and account name, the Base32 secret, and the
    /// algorithm, digits and period spelled out.
    /// </summary>
    /// <param name="base32Secret">The secret in Base32</param>
    public static string OtpAuthUri(string base32Secret) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"otpauth://totp/{Uri.EscapeDataString(TotpDefaults.Issuer)}:{Uri.EscapeDataString(TotpDefaults.AccountName)}?secret={base32Secret}&issuer={Uri.EscapeDataString(TotpDefaults.Issuer)}&algorithm=SHA1&digits={TotpDefaults.Digits}&period={TotpDefaults.StepSeconds}");
}
