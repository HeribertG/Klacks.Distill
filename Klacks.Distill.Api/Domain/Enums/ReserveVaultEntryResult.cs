// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the reservation of a vault entry ended. The member names are the words the extension reads from the refusal body
/// (<c>ServiceKeyTaken</c>, <c>TooManyEntries</c>), so they are never renamed.
/// </summary>
public enum ReserveVaultEntryResult
{
    Reserved,
    ServiceKeyInvalid,
    ServiceKeyTaken,
    TooManyEntries,
    VaultNotInitialized,
}
