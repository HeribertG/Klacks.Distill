// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A <c>linkStep</c> line: whether <see cref="LinkData"/> is a QR string or a pairing code, the data itself (a secret while it is
/// valid: whoever sees it can link his own phone, design D9) and its expiry. The string form never shows the data.
/// </summary>
public sealed record HelperLinkStep(bool IsCode, string LinkData, DateTime ExpiresUtc)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(IsCode)).Append(" = ").Append(IsCode).Append(", ").Append(nameof(ExpiresUtc)).Append(" = ").Append(ExpiresUtc);
        return true;
    }
}
