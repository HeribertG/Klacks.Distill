// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Limits of the source-account settings routes that take no secret (processing mode, display name, icon, step-back switch).
/// <see cref="SettingsBodyBytes"/>: the largest legitimate body (a display name at its length limit, every character JSON-escaped as
/// six bytes) stays near 1.2 KB, so a bigger body is refused with 413 before it is read.
/// </summary>
public static class SourceAccountRequestLimits
{
    public const int SettingsBodyBytes = 4 * 1024;
}
