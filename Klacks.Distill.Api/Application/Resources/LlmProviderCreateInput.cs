// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A provider the owner adds.
/// </summary>
/// <param name="ProviderId">Unique id, also the path segment of the provider routes</param>
/// <param name="ProviderName">Display name; cleaned before it is stored</param>
/// <param name="ApiKey">Key; null or blank stores none</param>
/// <param name="RequiresApiKey">Whether the provider needs a key to be used</param>
/// <param name="BaseUrl">Endpoint; null stores none (the provider cannot be used until one is set)</param>
/// <param name="ApiVersion">Optional API version (sent as a header by some providers)</param>
/// <param name="IsEnabled">Whether the provider may be used</param>
/// <param name="Priority">Order in the model update, 1 first</param>
public sealed class LlmProviderCreateInput
{
    [Required]
    [RegularExpression(LlmProviderRules.IdPattern)]
    public string ProviderId { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmProviderRules.NameMaxLength)]
    public string ProviderName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SecretInputLength)]
    public string? ApiKey { get; set; }

    public bool RequiresApiKey { get; set; }

    [MaxLength(FieldLimits.UrlLength)]
    public string? BaseUrl { get; set; }

    [RegularExpression(LlmProviderRules.ApiVersionPattern)]
    public string? ApiVersion { get; set; }

    public bool IsEnabled { get; set; }

    [Range(LlmProviderRules.MinPriority, LlmProviderRules.MaxPriority)]
    public int Priority { get; set; }
}
