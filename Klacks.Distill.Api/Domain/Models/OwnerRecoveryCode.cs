// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One recovery code of the owner, in <c>owner_recovery_code</c> (login design §7.1). Only a salted password hash of the normalized code
/// is stored (<see cref="CodeHash"/>), never the code. A code is used once: <see cref="UsedUtc"/> is set by a conditional update, so two
/// parallel uses cannot both pass. A new set replaces every earlier row; removing the owner removes its codes.
/// </summary>
public class OwnerRecoveryCode
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(FieldLimits.PasswordHashLength)]
    public string CodeHash { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime? UsedUtc { get; set; }

    public override string ToString() => nameof(OwnerRecoveryCode);
}
