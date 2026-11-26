// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Change of one stored provider.
/// </summary>
/// <param name="ApiKey">New key; null or blank keeps the stored key</param>
/// <param name="ClearApiKey">True removes the stored key; wins over <c>ApiKey</c></param>
/// <param name="BaseUrl">New endpoint; null or blank keeps the stored endpoint</param>
/// <param name="IsEnabled">Whether the provider may be used</param>
public sealed class LlmProviderUpdateInput
{
    [MaxLength(FieldLimits.SecretInputLength)]
    public string? ApiKey { get; set; }

    public bool ClearApiKey { get; set; }

    [Url]
    [MaxLength(FieldLimits.UrlLength)]
    public string? BaseUrl { get; set; }

    public bool IsEnabled { get; set; }
}
