// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the storing of an encrypted vault entry ended. The member names are the words the extension reads from the refusal body
/// (<c>VersionConflict</c>), so they are never renamed.
/// </summary>
public enum StoreVaultEntryResult
{
    Stored,
    NotFound,
    VersionConflict,
    CiphertextInvalid,
}
