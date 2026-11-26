// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of the owner row: the number of random bytes behind a security stamp (hex text of twice that length).
/// </summary>
public static class OwnerAccountDefaults
{
    public const int SecurityStampBytes = 32;
}
