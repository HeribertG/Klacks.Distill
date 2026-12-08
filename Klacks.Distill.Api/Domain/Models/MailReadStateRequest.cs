// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a mail read asks besides the new messages: the read state of the new messages themselves, and of the stored notes listed
/// here. The stored UIDs are asked for only while the folder still has the UID validity they were stored under. A checked UID that
/// left the folder and has an entry in <see cref="TrashCheckMessageIds"/> is looked up in the mailbox's trash folder by its
/// Message-ID, to tell a deleted mail from a moved one.
/// </summary>
/// <param name="UidValidity">The UID validity the check UIDs belong to, or null when there is nothing stored to check</param>
/// <param name="CheckUids">UIDs of stored notes whose read state the pass checks</param>
/// <param name="TrashCheckMessageIds">Per check UID that is not stored as gone yet its stored Message-ID; null or empty for none</param>
public sealed record MailReadStateRequest(
    long? UidValidity, IReadOnlyList<long> CheckUids, IReadOnlyDictionary<long, string>? TrashCheckMessageIds = null);
