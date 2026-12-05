// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body that carries one authenticator code (confirming a set-up, removing the authenticator).
/// </summary>
public sealed class TotpCodeInput
{
    [Required]
    [MaxLength(TotpDefaults.InputLength)]
    public string Code { get; set; } = string.Empty;
}