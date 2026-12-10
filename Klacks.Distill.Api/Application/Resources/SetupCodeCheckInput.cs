// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body that checks the one-time setup code of the first setup in the internet mode before the password step.
/// </summary>
public sealed class SetupCodeCheckInput
{
    [MaxLength(SetupCodeRules.MaxInputLength)]
    public string? SetupCode { get; set; }

    public override string ToString() => nameof(SetupCodeCheckInput);
}
