// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>message_ref</c>. <see cref="TelegramExcluded"/> stores a Telegram reference only with
/// <c>excluded_from_ai = true</c>, so no code path can make a Telegram message eligible for a model (the trigger of the messenger
/// migration already keeps the flag from being cleared). <see cref="ExpiredHoldsNoText"/> keeps a bare reference (state Expired, a
/// mail reference the retention purge keeps until the mailbox position has passed it) free of sender name, sender address, subject,
/// thread timestamp, Message-ID, chat context and service verdict. <see cref="ServiceKeyMatchesAuthenticity"/> and
/// <see cref="ServiceReasonOnlyVerified"/> keep the service verdict consistent, <see cref="ServiceAuthenticityKnown"/> admits only the
/// values of <see cref="ServiceAuthenticity"/>, and <see cref="FailedKeepsNoMessageId"/> keeps a forged mail's reference free of a
/// Message-ID (no open link can be built from it). <see cref="LinkedDeviceExcluded"/> does the same as <see cref="TelegramExcluded"/>
/// for WhatsApp and Signal references.
/// </summary>
public static class MessageRefCheckConstraints
{
    public const string TelegramExcludedName = "ck_message_ref_telegram_excluded";

    public static string TelegramExcluded { get; } =
        $"platform <> {(int)MessagePlatform.Telegram} OR excluded_from_ai = true";

    public const string ExpiredHoldsNoTextName = "ck_message_ref_expired_holds_no_text";

    public static string ExpiredHoldsNoText { get; } =
        $"state <> {(int)ProcessingState.Expired} OR (sender_name = '' AND sender_address = '' AND subject = '' AND chat_thread_ts IS NULL AND internet_message_id IS NULL AND chat_context IS NULL AND service_key IS NULL AND service_authenticity = {(int)ServiceAuthenticity.None} AND service_reason IS NULL)";

    public const string ServiceKeyMatchesAuthenticityName = "ck_message_ref_service_key_matches_authenticity";

    public static string ServiceKeyMatchesAuthenticity { get; } =
        $"(service_key IS NULL) = (service_authenticity = {(int)ServiceAuthenticity.None})";

    public const string ServiceReasonOnlyVerifiedName = "ck_message_ref_service_reason_only_verified";

    public static string ServiceReasonOnlyVerified { get; } =
        $"service_reason IS NULL OR service_authenticity = {(int)ServiceAuthenticity.Verified}";

    public const string ServiceAuthenticityKnownName = "ck_message_ref_service_authenticity_known";

    public static string ServiceAuthenticityKnown { get; } =
        $"service_authenticity BETWEEN {(int)ServiceAuthenticity.None} AND {(int)ServiceAuthenticity.Failed}";

    public const string FailedKeepsNoMessageIdName = "ck_message_ref_failed_keeps_no_message_id";

    public static string FailedKeepsNoMessageId { get; } =
        $"service_authenticity <> {(int)ServiceAuthenticity.Failed} OR internet_message_id IS NULL";

    public const string LinkedDeviceExcludedName = "ck_message_ref_linked_device_excluded";

    public static string LinkedDeviceExcluded { get; } =
        $"platform NOT IN ({(int)MessagePlatform.WhatsApp}, {(int)MessagePlatform.Signal}) OR excluded_from_ai = true";
}
