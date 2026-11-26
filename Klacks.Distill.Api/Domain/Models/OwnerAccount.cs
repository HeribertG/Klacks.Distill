// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The one owner of the installation. <see cref="PasswordHash"/> is a PBKDF2 hash, never the password. <see cref="SecurityStamp"/>
/// is copied into every session cookie; a new stamp ends every session issued with the old one.
/// </summary>
public class OwnerAccount
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.PasswordHashLength)]
    public string PasswordHash { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SecurityStampLength)]
    public string SecurityStamp { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime PasswordChangedUtc { get; set; }
}
