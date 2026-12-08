// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A paired browser extension in <c>vault_device</c>. Only the lower-case hex SHA-256 of its device token is stored
/// (<see cref="TokenHash"/>); the device is bound to the extension origin seen at pairing (<see cref="Origin"/>) and is refused once
/// <see cref="RevokedUtc"/> is set. The string form names the type only.
/// </summary>
public class VaultDevice
{
    public Guid Id { get; set; }

    [MaxLength(VaultDefaults.DeviceNameLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(VaultDefaults.TokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(VaultDefaults.ExtensionOriginLength)]
    public string Origin { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }

    public override string ToString() => nameof(VaultDevice);
}
