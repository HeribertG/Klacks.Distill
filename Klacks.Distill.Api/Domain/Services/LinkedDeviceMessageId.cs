// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that builds and checks the external id of a linked-device message (design D11, contract section 5) and the shape of
/// a keyed id (<see cref="IsKey"/>: exactly <see cref="KeyLength"/> characters of the upper-case base32 alphabet, never a phone
/// number or a raw network id). WhatsApp: chat key, a colon, the message id (ASCII letters and digits, at most
/// <see cref="MaxWhatsAppMessageIdLength"/>). Signal: sender key, a colon, the sent time in milliseconds (positive decimal, no leading
/// zero, at most <see cref="MaxTimestampDigits"/> digits).
/// </summary>
public static class LinkedDeviceMessageId
{
    public const int KeyLength = 26;
    public const int MaxWhatsAppMessageIdLength = 64;
    public const int MaxTimestampDigits = 19;

    private const char Separator = ':';
    private const char LeadingZero = '0';
    private const int PartCount = 2;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const string BadKeyMessage = "A key is 26 upper-case base32 characters.";
    private const string BadMessageIdMessage = "A WhatsApp message id is 1 to 64 ASCII letters and digits.";

    public static bool IsKey([NotNullWhen(true)] string? value) =>
        value is { Length: KeyLength } && value.All(character => Base32Alphabet.Contains(character));

    public static string BuildWhatsApp(string chatKey, string messageId)
    {
        if (!IsKey(chatKey))
        {
            throw new ArgumentException(BadKeyMessage, nameof(chatKey));
        }

        if (!IsWhatsAppMessageId(messageId))
        {
            throw new ArgumentException(BadMessageIdMessage, nameof(messageId));
        }

        return $"{chatKey}{Separator}{messageId}";
    }

    public static string BuildSignal(string senderKey, long sentTimestampMs)
    {
        if (!IsKey(senderKey))
        {
            throw new ArgumentException(BadKeyMessage, nameof(senderKey));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sentTimestampMs);
        return $"{senderKey}{Separator}{sentTimestampMs.ToString(CultureInfo.InvariantCulture)}";
    }

    public static bool IsValid(HelperNetwork network, [NotNullWhen(true)] string? externalId)
    {
        var parts = (externalId ?? string.Empty).Split(Separator);
        if (parts.Length != PartCount || !IsKey(parts[0]))
        {
            return false;
        }

        return network switch
        {
            HelperNetwork.WhatsApp => IsWhatsAppMessageId(parts[1]),
            HelperNetwork.Signal => IsTimestamp(parts[1]),
            _ => false,
        };
    }

    public static string KeyPartOf(string externalId)
    {
        var separator = externalId.IndexOf(Separator);
        return separator < 0 ? string.Empty : externalId[..separator];
    }

    private static bool IsWhatsAppMessageId(string? value) =>
        value is { Length: > 0 and <= MaxWhatsAppMessageIdLength } && value.All(char.IsAsciiLetterOrDigit);

    private static bool IsTimestamp(string value) =>
        value.Length is > 0 and <= MaxTimestampDigits
        && value[0] != LeadingZero
        && value.All(char.IsAsciiDigit)
        && long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
        && parsed > 0;
}
