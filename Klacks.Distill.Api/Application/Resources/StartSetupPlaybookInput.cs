// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class StartSetupPlaybookInput
{
    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string Kind { get; set; } = string.Empty;
}
