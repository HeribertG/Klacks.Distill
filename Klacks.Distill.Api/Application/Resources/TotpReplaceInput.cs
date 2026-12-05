// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The optional body of the start of an authenticator set-up: a current code of the authenticator in use, needed to replace it.
/// </summary>
public sealed class TotpReplaceInput
{
    [MaxLength(TotpDefaults.InputLength)]
    public string? CurrentCode { get; set; }
}