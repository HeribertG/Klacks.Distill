// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// What a session needs to start a helper: the account, the network its helper must name, the store path, the two keys (only ever
/// written into the <c>start</c> line) and the preview switch. The string form shows the account and the network only.
/// </summary>
public sealed record HelperSessionStart(
    Guid AccountId, HelperNetwork Network, string StorePath, byte[] StoreKey, byte[] IdKey, bool PreviewEnabled)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(" = ").Append(AccountId).Append(", ").Append(nameof(Network)).Append(" = ").Append(Network);
        return true;
    }
}
