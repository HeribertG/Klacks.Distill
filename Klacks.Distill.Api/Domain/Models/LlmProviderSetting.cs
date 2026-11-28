// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

public class LlmProviderSetting
{
    public Guid Id { get; set; }

    [MaxLength(FieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string ProviderName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SecretLength)]
    public string? ProtectedApiKey { get; set; }

    [MaxLength(FieldLimits.UrlLength)]
    public string? BaseUrl { get; set; }

    [MaxLength(FieldLimits.ApiVersionLength)]
    public string? ApiVersion { get; set; }

    public bool RequiresApiKey { get; set; }

    public bool IsEnabled { get; set; }

    public int Priority { get; set; }
}
