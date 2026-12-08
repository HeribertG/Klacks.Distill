// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a successful reservation: the id the extension binds into the entry's encryption before it stores version 1.
/// </summary>
/// <param name="EntryId">The server-assigned id of the reserved entry</param>
public sealed record VaultEntryReserved(Guid EntryId);
