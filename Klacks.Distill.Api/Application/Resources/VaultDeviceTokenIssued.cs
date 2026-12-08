// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a successful pairing. <see cref="PlainKey"/> is the only time the device token leaves the server; the string form of
/// this record shows the device id only.
/// </summary>
/// <param name="DeviceId">The id of the new device</param>
/// <param name="PlainKey">The device token, shown once</param>
public sealed record VaultDeviceTokenIssued(Guid DeviceId, string PlainKey)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(DeviceId)).Append(" = ").Append(DeviceId);
        return true;
    }
}
