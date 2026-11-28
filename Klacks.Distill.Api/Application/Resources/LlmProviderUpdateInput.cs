// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Change of one stored provider.
/// </summary>
/// <param name="ApiKey">New key; null or blank keeps the stored key</param>
/// <param name="ClearApiKey">True removes the stored key; wins over <c>ApiKey</c></param>
/// <param name="BaseUrl">New endpoint; null or blank keeps the stored endpoint</param>
/// <param name="IsEnabled">Whether the provider may be used</param>
/// <param name="ProviderName">New display name, cleaned before it is stored; null keeps the stored name</param>
/// <param name="RequiresApiKey">Whether the provider needs a key; null keeps the stored value</param>
/// <param name="ApiVersion">New API version; null keeps the stored value</param>
/// <param name="Priority">New order in the model update, 1 first; null keeps the stored value</param>
public sealed class LlmProviderUpdateInput
{
    [MaxLength(LlmProviderRules.NameMaxLength)]
    public string? ProviderName { get; set; }

    public bool? RequiresApiKey { get; set; }

    [RegularExpression(LlmProviderRules.ApiVersionPattern)]
    public string? ApiVersion { get; set; }

    [Range(LlmProviderRules.MinPriority, LlmProviderRules.MaxPriority)]
    public int? Priority { get; set; }

    [MaxLength(FieldLimits.SecretInputLength)]
    public string? ApiKey { get; set; }

    public bool ClearApiKey { get; set; }

    [Url]
    [MaxLength(FieldLimits.UrlLength)]
    public string? BaseUrl { get; set; }

    public bool IsEnabled { get; set; }
}
