// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

public class LlmModelSetting
{
    public Guid Id { get; set; }

    [MaxLength(FieldLimits.ModelIdLength)]
    public string ModelId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string ModelName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ModelIdLength)]
    public string ApiModelId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    public bool IsEnabled { get; set; }

    public bool IsDefault { get; set; }

    public bool AddedBySync { get; set; }
}
