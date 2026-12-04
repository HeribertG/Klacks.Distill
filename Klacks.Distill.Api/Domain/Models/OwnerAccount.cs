// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The one owner of the installation. <see cref="PasswordHash"/> is a PBKDF2 hash, never the password. The sessions are rows of
/// <c>owner_session</c> that belong to this row; removing the owner removes them.
/// </summary>
public class OwnerAccount
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.PasswordHashLength)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime PasswordChangedUtc { get; set; }
}
