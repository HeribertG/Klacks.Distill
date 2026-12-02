// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Change of the speech settings. <c>Engine</c> is required and a defined value of the enum.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>LocalStt</c> needs an address (sent now or stored before)</param>
/// <param name="LocalSttUrl">Address of the local speech service; null keeps the stored address, blank removes it (and with it the
/// stored key unless a key is sent too)</param>
/// <param name="ApiKey">New access key; null or blank keeps the stored key</param>
/// <param name="ClearApiKey">True removes the stored key; wins over <c>ApiKey</c></param>
/// <param name="SpokenReplies">Whether answers are read aloud; null keeps the stored value (on when nothing is stored)</param>
/// <param name="ReplyVoice">The voice that reads them, one of the ten voice ids; null keeps the stored voice</param>
public sealed class SpeechSettingsInput
{
    [Required]
    [EnumDataType(typeof(SpeechEngine))]
    public SpeechEngine? Engine { get; set; }

    [MaxLength(FieldLimits.UrlLength)]
    public string? LocalSttUrl { get; set; }

    [MaxLength(FieldLimits.SecretInputLength)]
    public string? ApiKey { get; set; }

    public bool ClearApiKey { get; set; }

    public bool? SpokenReplies { get; set; }

    [MaxLength(FieldLimits.ReplyVoiceLength)]
    public string? ReplyVoice { get; set; }
}
