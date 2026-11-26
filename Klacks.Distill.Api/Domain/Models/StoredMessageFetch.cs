// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Result of reading one stored message again by its external id.
/// </summary>
/// <param name="Status">Found; gone from the folder; the folder's UID validity no longer matches the stored one; or there but unreadable</param>
/// <param name="Message">The message when it was found, otherwise null; its body exists only in memory</param>
public sealed record StoredMessageFetch(StoredMessageStatus Status, SourceMessage? Message = null);
