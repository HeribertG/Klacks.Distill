// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>speech_setting</c>: the engine for speech input, the address of the local speech service (normalised, with a
/// trailing slash) and its access key, which is stored only encrypted, whether answers are read aloud (on until the owner switches it
/// off) and the voice that reads them (one of <see cref="SpeechVoiceIds.All"/>). No row means <see cref="SpeechEngine.None"/>. One row at most
/// (<see cref="SingleRowIds.SpeechSetting"/>).
/// </summary>
public class SpeechSetting
{
    public int Id { get; set; }

    public SpeechEngine Engine { get; set; }

    [MaxLength(FieldLimits.UrlLength)]
    public string? LocalSttUrl { get; set; }

    [MaxLength(FieldLimits.SecretLength)]
    public string? ProtectedApiKey { get; set; }

    public bool SpokenReplies { get; set; } = true;

    [MaxLength(FieldLimits.ReplyVoiceLength)]
    public string ReplyVoice { get; set; } = SpeechVoiceIds.Default;

    public DateTime UpdatedUtc { get; set; }
}
