// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Klacks.Distill.Api.Domain.Models.Assistant;

public class LLMModel
{
    [Required]
    [MaxLength(50)]
    public string ModelId { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(100)]
    public string ModelName { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(50)]
    public string ApiModelId { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(50)]
    public string ProviderId { get; set; } = string.Empty;
    
    public bool IsEnabled { get; set; }
    
    public bool IsDefault { get; set; }
    
    [Column(TypeName = "decimal(10, 6)")]
    public decimal CostPerInputToken { get; set; } // Cost per 1000 tokens
    
    [Column(TypeName = "decimal(10, 6)")]
    public decimal CostPerOutputToken { get; set; } // Cost per 1000 tokens

    /// <summary>
    /// Cost per 1000 prompt tokens written into the provider's prompt cache. Null means the provider
    /// falls back to its documented multiple of <see cref="CostPerInputToken"/>, which also depends on
    /// the requested cache TTL — set this explicitly once a model's rate is known.
    /// </summary>
    [Column(TypeName = "decimal(10, 6)")]
    public decimal? CostPerCacheWriteToken { get; set; }

    /// <summary>
    /// Cost per 1000 prompt tokens served from the provider's prompt cache. Null means the provider
    /// falls back to its documented multiple of <see cref="CostPerInputToken"/>.
    /// </summary>
    [Column(TypeName = "decimal(10, 6)")]
    public decimal? CostPerCacheReadToken { get; set; }


    /// <summary>
    /// Operator-maintained JSON map of request parameters this model deviates on, e.g. {"temperature": false}.
    /// A parameter listed here overrides the built-in default rule; anything not listed stays undecided.
    /// Exists because Klacks cannot know which provider or model a customer runs, so a newly discovered
    /// incompatibility must be fixable in the settings instead of requiring a release.
    /// </summary>
    public string? SupportedParameters { get; set; }

    public int MaxTokens { get; set; } = LLMModelDefaults.DefaultModelMaxTokens;
    
    public int ContextWindow { get; set; } = LLMModelDefaults.DefaultContextWindow;
    
    [MaxLength(500)]
    public string? Description { get; set; }
    
    [MaxLength(50)]
    public string? Category { get; set; }
    
    public DateTime? ReleasedAt { get; set; }
    
    public DateTime? DeprecatedAt { get; set; }
}