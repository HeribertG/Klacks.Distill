// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that builds and reads the external id of a Telegram message: a peer key (<c>u</c> + user id for a private chat,
/// <c>g</c> + chat id for a basic group, <c>s</c> + channel id for a supergroup; the ids of users, chats and channels overlap, so the
/// letter keeps them apart), a colon, and the message id. Ids are positive decimal numbers without sign, spaces or leading zeros;
/// a channel has no key because channels are never read. <see cref="PeerKey"/> refuses a zero or negative id, so the marked
/// <c>-100…</c> form of a supergroup id can never become a key. An edited message keeps its id and therefore its external id.
/// </summary>
public static class TelegramMessageId
{
    public const char UserPrefix = 'u';
    public const char BasicGroupPrefix = 'g';
    public const char SupergroupPrefix = 's';

    private const char Separator = ':';
    private const char LeadingZero = '0';
    private const int PartCount = 2;
    private const int MinPeerKeyLength = 2;

    public static string PeerKey(TelegramPeerKind kind, long peerId) => kind switch
    {
        _ when peerId <= 0 => throw new ArgumentOutOfRangeException(
            nameof(peerId), "A peer key takes Telegram's bare positive id, never zero or a marked negative id."),
        TelegramPeerKind.User => UserPrefix + Decimal(peerId),
        TelegramPeerKind.BasicGroup => BasicGroupPrefix + Decimal(peerId),
        TelegramPeerKind.Supergroup => SupergroupPrefix + Decimal(peerId),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A channel has no peer key; channels are never read."),
    };

    public static string Build(string peerKey, int messageId) =>
        $"{peerKey}{Separator}{messageId.ToString(CultureInfo.InvariantCulture)}";

    public static bool TryParsePeerKey(string? peerKey, out TelegramPeerKind kind, out long peerId)
    {
        kind = default;
        peerId = 0;
        if (string.IsNullOrEmpty(peerKey) || peerKey.Length < MinPeerKeyLength)
        {
            return false;
        }

        TelegramPeerKind? parsedKind = peerKey[0] switch
        {
            UserPrefix => TelegramPeerKind.User,
            BasicGroupPrefix => TelegramPeerKind.BasicGroup,
            SupergroupPrefix => TelegramPeerKind.Supergroup,
            _ => null,
        };
        if (parsedKind is not { } known || !TryPositive(peerKey[1..], out long id))
        {
            return false;
        }

        kind = known;
        peerId = id;
        return true;
    }

    public static bool TryParse(string? externalId, out TelegramPeerKind kind, out long peerId, out int messageId)
    {
        kind = default;
        peerId = 0;
        messageId = 0;
        var parts = (externalId ?? string.Empty).Split(Separator);
        if (parts.Length != PartCount
            || !TryParsePeerKey(parts[0], out var parsedKind, out var parsedPeer)
            || !TryPositive(parts[1], out long parsedMessage)
            || parsedMessage > int.MaxValue)
        {
            return false;
        }

        kind = parsedKind;
        peerId = parsedPeer;
        messageId = (int)parsedMessage;
        return true;
    }

    private static string Decimal(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryPositive(string digits, out long value)
    {
        value = 0;
        return digits.Length > 0
            && digits[0] != LeadingZero
            && digits.All(char.IsAsciiDigit)
            && long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value > 0;
    }
}
