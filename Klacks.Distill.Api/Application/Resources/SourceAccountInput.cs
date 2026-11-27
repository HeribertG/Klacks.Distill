// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class SourceAccountInput
{
    private const int MinPort = 1;
    private const int MaxPort = 65535;

    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.HostLength)]
    public string Host { get; set; } = string.Empty;

    [Range(MinPort, MaxPort)]
    public int Port { get; set; }

    public bool UseSsl { get; set; } = true;

    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [MaxLength(FieldLimits.SecretInputLength)]
    public string Password { get; set; } = string.Empty;

    [AccountIconKey]
    public string? IconKey { get; set; }
}
