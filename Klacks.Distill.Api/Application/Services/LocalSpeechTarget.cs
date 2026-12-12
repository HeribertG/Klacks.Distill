// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one place that knows where the local speech service is and which speech settings apply. The address is the configured one
/// (<see cref="SpeechServiceOptions"/>, checked when the API starts), never one from the database or the owner. Without a stored row
/// the defaults apply: speech input with the local service on, answers read aloud when the service runs on this machine
/// (or is the internal speech service of the same server), the default
/// voice; so speech works on a fresh installation without the owner choosing anything. A stored row whose switch or voice is null
/// takes the same default for that field; the AI correction of the recognised text is on unless the owner switched it off, the local
/// cleanup is off unless the owner switched it on.
/// </summary>
/// <param name="options">The configured address of the local speech service</param>
public sealed class LocalSpeechTarget(IOptions<SpeechServiceOptions> options)
{
    /// <summary>
    /// The normalised configured address, with a trailing slash.
    /// </summary>
    public string Address { get; } = options.Value.NormalizedLocalSttUrl
        ?? throw new InvalidOperationException(SpeechServiceOptions.InvalidAddressMessage);

    /// <param name="stored">The stored row; null when nothing is stored</param>
    public EffectiveSpeechSettings Resolve(SpeechSetting? stored) =>
        stored is null
            ? new EffectiveSpeechSettings(SpeechEngine.LocalStt, IsOnThisMachine(), SpeechVoiceIds.Default)
            : new EffectiveSpeechSettings(
                stored.Engine, stored.SpokenReplies ?? IsOnThisMachine(), stored.ReplyVoice ?? SpeechVoiceIds.Default, stored.AiCorrection ?? true,
                stored.Cleanup ?? false);

    private bool IsOnThisMachine()
    {
        var host = new Uri(Address).DnsSafeHost;
        return LlmProviderEndpointRule.IsThisMachine(host) || options.Value.IsInternalServiceHost(host);
    }
}
