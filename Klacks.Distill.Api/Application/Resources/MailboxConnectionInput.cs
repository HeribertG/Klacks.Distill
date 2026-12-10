// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The new connection settings of a password mailbox. Server, port, encryption and user name are checked like on create; the password
/// is optional: null or empty keeps the stored one, any other text replaces it exactly as given (never trimmed, at most 800
/// characters).
/// </summary>
public sealed class MailboxConnectionInput
{
    private const int MinPort = 1;
    private const int MaxPort = 65535;

    [Required]
    [MaxLength(FieldLimits.HostLength)]
    public string Host { get; set; } = string.Empty;

    [Range(MinPort, MaxPort)]
    public int Port { get; set; }

    public bool UseSsl { get; set; } = true;

    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string UserName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SecretInputLength)]
    public string? Password { get; set; }
}
