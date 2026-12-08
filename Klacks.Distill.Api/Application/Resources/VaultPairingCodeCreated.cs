// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a created pairing code. <see cref="Code"/> is the only time the code leaves the server; the string form of this
/// record shows the expiry only.
/// </summary>
/// <param name="Code">The code in two groups, for example <c>ABCD-EFGH</c>, shown once</param>
/// <param name="ExpiresUtc">When the code stops working</param>
public sealed record VaultPairingCodeCreated(string Code, DateTime ExpiresUtc)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExpiresUtc)).Append(" = ").Append(ExpiresUtc);
        return true;
    }
}
