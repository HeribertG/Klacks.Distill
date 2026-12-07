// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What a mail read asks besides the new messages: the read state of the new messages themselves, and of the stored notes listed
/// here. The stored UIDs are asked for only while the folder still has the UID validity they were stored under.
/// </summary>
/// <param name="UidValidity">The UID validity the check UIDs belong to, or null when there is nothing stored to check</param>
/// <param name="CheckUids">UIDs of stored notes whose read state the pass checks</param>
public sealed record MailReadStateRequest(long? UidValidity, IReadOnlyList<long> CheckUids);
