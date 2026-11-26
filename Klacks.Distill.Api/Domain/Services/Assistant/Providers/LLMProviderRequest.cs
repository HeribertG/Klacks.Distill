// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Providers;

public class LLMProviderRequest
{
    public string Message { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;

    /// <summary>
    /// Volatile per-turn addition to <see cref="SystemPrompt"/> — pending notes, recently touched
    /// entities, mood hint, retrieved memories, and any confirmation/ask/recipe instruction text.
    /// Kept separate so a provider that supports split prompt caching (Anthropic) can send it as a
    /// second, uncached content block while <see cref="SystemPrompt"/> stays eligible for caching.
    /// Null or empty when nothing volatile applies to this turn.
    /// </summary>
    public string? VolatileSystemPrompt { get; set; }

    /// <summary>
    /// The system prompt as sent by providers that do not split it into cache blocks:
    /// <see cref="SystemPrompt"/> followed by <see cref="VolatileSystemPrompt"/> when present.
    /// </summary>
    public string EffectiveSystemPrompt =>
        string.IsNullOrEmpty(VolatileSystemPrompt)
            ? SystemPrompt
            : string.IsNullOrEmpty(SystemPrompt) ? VolatileSystemPrompt : $"{SystemPrompt}\n\n{VolatileSystemPrompt}";

    public string ModelId { get; set; } = string.Empty;

    /// <summary>
    /// Raw operator declarations from <see cref="LLMModel.SupportedParameters"/> for the target model.
    /// Null means nothing was declared, so providers fall back to their built-in default rules.
    /// </summary>
    public string? SupportedParameters
    {
        get => _supportedParameters;
        set
        {
            _supportedParameters = value;
            _declaredParameterSupport = null;
        }
    }

    /// <summary>
    /// <see cref="SupportedParameters"/> parsed once per request, for <see cref="LLMModelParameterPolicy"/>.
    /// </summary>
    public ModelParameterSupport DeclaredParameterSupport =>
        _declaredParameterSupport ??= ModelParameterSupport.Parse(_supportedParameters);

    private string? _supportedParameters;

    private ModelParameterSupport? _declaredParameterSupport;
    public List<LLMMessage> ConversationHistory { get; set; } = new();
    public List<LLMFunction> AvailableFunctions { get; set; } = new();
    public double Temperature { get; set; } = LLMModelDefaults.DefaultTemperature;
    public int MaxTokens { get; set; } = LLMModelDefaults.DefaultRequestMaxTokens;
    public decimal CostPerInputToken { get; set; }
    public decimal CostPerOutputToken { get; set; }

    /// <summary>
    /// Cost per 1000 prompt-cache write tokens. Null lets the provider apply its own documented
    /// multiple of <see cref="CostPerInputToken"/>.
    /// </summary>
    public decimal? CostPerCacheWriteToken { get; set; }

    /// <summary>
    /// Cost per 1000 prompt-cache read tokens. Null lets the provider apply its own documented
    /// multiple of <see cref="CostPerInputToken"/>.
    /// </summary>
    public decimal? CostPerCacheReadToken { get; set; }
    public bool Stream { get; set; }

    /// <summary>
    /// Per-turn tool-call policy passed through to providers that use the modern OpenAI "tools"
    /// format ("auto" lets the model decide, "required" forces at least one tool call). Null falls
    /// back to the provider default ("auto"). Set to "required" for state-changing (mutation) turns
    /// so a weak model cannot answer in prose while silently performing no action.
    /// </summary>
    public string? ToolChoice { get; set; }

    /// <summary>
    /// Optional PNG image bytes that providers with vision support attach as a
    /// content block alongside the user <see cref="Message"/>. Providers that
    /// cannot handle images ignore this field. Currently consumed by Holistic Harmonizer
    /// to render the schedule grid for vision-capable Claude models.
    /// </summary>
    public byte[]? ImagePng { get; set; }

    /// <summary>
    /// Controls the internal reasoning/thinking token budget for models that support it.
    /// 0 = disable thinking entirely (use for simple tasks like greeting composition).
    /// Null = use the model's default budget.
    /// Providers that do not support thinking ignore this field.
    /// </summary>
    public int? ThinkingBudgetTokens { get; set; }

    /// <summary>
    /// Invoked by streaming providers once the token counters for this call are known. A streaming
    /// call yields text and therefore cannot return an <see cref="LLMUsage"/>, so without this the
    /// counters never reach the caller and every streamed turn persists zeros. Providers that do not
    /// report usage while streaming leave it uninvoked.
    /// </summary>
    public Action<LLMUsage>? OnStreamUsage { get; set; }

    /// <summary>
    /// Optional stop sequences: generation halts as soon as any of these strings would be produced.
    /// Used to stop a model from emitting a tool call as literal text (which never executes) — the
    /// generation is cut off at the opening markup instead of leaking it to the user. Providers that
    /// do not support stop sequences ignore this field.
    /// </summary>
    public List<string>? StopSequences { get; set; }

    /// <summary>
    /// True when every text of the request is written by Klacks itself (prompt translation), not by users or from data.
    /// The pseudonymisation then replaces single-word names only when capitalised like the stored name, so a German
    /// word such as "kurz" in a fixed prompt segment is not taken for an employee named Kurz and stored in a translation.
    /// </summary>
    public bool IsKlacksAuthoredText { get; set; }
}