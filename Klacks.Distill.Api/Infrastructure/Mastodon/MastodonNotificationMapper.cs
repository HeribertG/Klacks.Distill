// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The trust boundary for one notification of the list. Only <c>mention</c> with a status is ever kept; every other type (and
/// a mention without a status, and a mention the owner made of himself) is noise: skipped and not counted. An id of the notification,
/// the status or the sender that is not a <see cref="MastodonId"/>, a time that cannot be read and a sender without a name are
/// malformed: the item is dropped and counted. A mention is a direct message when the status is <c>direct</c>, else a reply when the
/// status answers the owner's account, else a mention. A content warning replaces the text: the hidden content is never read. The
/// text is the status HTML turned to plain text; the sender name is the cleaned display name (else the account name) capped at
/// <see cref="MastodonDefaults.MaxSenderNameChars"/>; the sender address is the account name, with the instance host appended for a
/// local account, capped at <see cref="FieldLimits.HostLength"/>; the time is read as UTC.
/// </summary>
internal static class MastodonNotificationMapper
{
    private const char AtSign = '@';

    /// <summary>
    /// Maps one element of the list.
    /// </summary>
    /// <param name="element">One element of the notification list</param>
    /// <param name="ownAccountId">The owner's own account id on the instance</param>
    /// <param name="host">The instance host, appended to the name of a local account</param>
    /// <param name="dropped">True when the item was malformed and is counted as dropped</param>
    /// <returns>The addressed notification, or null for noise and for a malformed item</returns>
    internal static AddressedNotification? Map(JsonElement element, string ownAccountId, string host, out bool dropped)
    {
        dropped = false;
        if (element.ValueKind != JsonValueKind.Object)
        {
            dropped = true;
            return null;
        }

        var status = MastodonJsonReader.Child(element, MastodonApiConstants.StatusProperty);
        if (!string.Equals(MastodonJsonReader.ReadString(element, MastodonApiConstants.TypeProperty), MastodonApiConstants.AddressedType, StringComparison.Ordinal)
            || status.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var account = MastodonJsonReader.Child(element, MastodonApiConstants.AccountProperty);
        var id = MastodonJsonReader.ReadString(element, MastodonApiConstants.IdProperty);
        var statusId = MastodonJsonReader.ReadString(status, MastodonApiConstants.IdProperty);
        var accountId = MastodonJsonReader.ReadString(account, MastodonApiConstants.IdProperty);
        if (!MastodonId.IsId(id) || !MastodonId.IsId(statusId) || !MastodonId.IsId(accountId))
        {
            dropped = true;
            return null;
        }

        if (string.Equals(accountId, ownAccountId, StringComparison.Ordinal))
        {
            return null;
        }

        var acct = MastodonJsonReader.ReadString(account, MastodonApiConstants.AcctProperty);
        var address = AddressOf(acct, host);
        if (!TryReadCreated(element, out var createdUtc) || address.Length == 0)
        {
            dropped = true;
            return null;
        }

        var name = TextSanitizer.CleanName(MastodonJsonReader.ReadString(account, MastodonApiConstants.DisplayNameProperty), MastodonDefaults.MaxSenderNameChars);
        return new AddressedNotification(
            id,
            statusId,
            KindOf(status, ownAccountId),
            name.Length > 0 ? name : TextSanitizer.CleanName(acct, MastodonDefaults.MaxSenderNameChars),
            address,
            TextOf(status),
            createdUtc,
            MastodonJsonReader.ReadBool(account, MastodonApiConstants.BotProperty),
            null);
    }

    private static NetworkNotificationKind KindOf(JsonElement status, string ownAccountId)
    {
        if (string.Equals(MastodonJsonReader.ReadString(status, MastodonApiConstants.VisibilityProperty), MastodonApiConstants.DirectVisibility, StringComparison.Ordinal))
        {
            return NetworkNotificationKind.DirectMessage;
        }

        return string.Equals(MastodonJsonReader.ReadString(status, MastodonApiConstants.InReplyToAccountIdProperty), ownAccountId, StringComparison.Ordinal)
            ? NetworkNotificationKind.Reply
            : NetworkNotificationKind.Mention;
    }

    private static string TextOf(JsonElement status)
    {
        var warning = TextSanitizer.Clean(
            MastodonJsonReader.ReadString(status, MastodonApiConstants.SpoilerTextProperty), MastodonDefaults.MaxBodyChars, allowLineBreaks: true).Trim();
        return warning.Length > 0
            ? warning
            : MastodonHtmlText.ToPlainText(MastodonJsonReader.ReadString(status, MastodonApiConstants.ContentProperty));
    }

    private static string AddressOf(string? acct, string host)
    {
        var named = TextSanitizer.CleanName(acct, FieldLimits.HostLength);
        if (named.Contains(AtSign))
        {
            return named;
        }

        var local = TextSanitizer.CleanName(acct, FieldLimits.HostLength - host.Length - 1);
        return local.Length == 0 ? string.Empty : $"{local}{AtSign}{host}";
    }

    private static bool TryReadCreated(JsonElement element, out DateTime createdUtc)
    {
        createdUtc = default;
        var raw = MastodonJsonReader.ReadString(element, MastodonApiConstants.CreatedAtProperty);
        if (raw is null || !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return false;
        }

        createdUtc = parsed.UtcDateTime;
        return true;
    }
}
