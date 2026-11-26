// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Domain.Models.Assistant;

public class LLMProvider
{
    [Required]
    [MaxLength(50)]
    public string ProviderId { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ProviderName { get; set; } = string.Empty;

    [JsonIgnore]
    [MaxLength(2000)]
    public string? ApiKey { get; set; }

    [NotMapped]
    public bool HasApiKey => !string.IsNullOrEmpty(ApiKey); 
    
    public bool IsEnabled { get; set; }

    public bool RequiresApiKey { get; set; } = true;

    [MaxLength(200)]
    public string? BaseUrl { get; set; } 
    
    [MaxLength(50)]
    public string? ApiVersion { get; set; }
    
    public int Priority { get; set; } 
    
    [Column(TypeName = "jsonb")]
    public Dictionary<string, object>? Settings { get; set; }
}