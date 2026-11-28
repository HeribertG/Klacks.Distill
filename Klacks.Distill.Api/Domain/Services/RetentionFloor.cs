// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The retention floor, the one rule shared by the chat intake and the purge: a chat message received at or before
/// <c>now − retention</c> is too old. No chat reader takes such a message (the Slack and Telegram passes start their reading window no
/// earlier than the floor, and the message processor refuses it before anything is stored), so the purge may remove a chat reference
/// once its message is too old: the floor only rises with the clock, and anything delivered again later is older than it. The
/// retention days are given by the caller (the one constant <c>PipelineDefaults.NoteRetentionDays</c>).
/// </summary>
public static class RetentionFloor
{
    /// <param name="nowUtc">The current UTC time</param>
    /// <param name="retentionDays">The retention period in days</param>
    public static DateTime Of(DateTime nowUtc, int retentionDays) => nowUtc.AddDays(-retentionDays);

    /// <param name="receivedUtc">When the source says the message was sent</param>
    /// <param name="floorUtc">The floor from <see cref="Of"/></param>
    public static bool IsTooOld(DateTime receivedUtc, DateTime floorUtc) => receivedUtc <= floorUtc;

    /// <param name="startUtc">The start of a reading window</param>
    /// <param name="floorUtc">The floor from <see cref="Of"/></param>
    public static DateTime NoEarlierThan(DateTime startUtc, DateTime floorUtc) => startUtc > floorUtc ? startUtc : floorUtc;
}
