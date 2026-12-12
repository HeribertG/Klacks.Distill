// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>speech_setting</c>: the engine for speech input, whether answers are read aloud and the voice that reads them
/// (one of <see cref="SpeechVoiceIds.All"/>). No row means the defaults (Application <c>LocalSpeechTarget</c>); a null
/// <see cref="SpokenReplies"/> or <see cref="ReplyVoice"/> means "never chosen" and also takes the default, so saving the engine alone
/// never fixes a default as the owner's choice. A null <see cref="AiCorrection"/> means "never chosen" too and takes the default (on):
/// the recognised text of the assistant bar is then corrected by the owner's default model. A null <see cref="Cleanup"/> means "never
/// chosen" and takes the default (off): the local cleanup of dictated German text runs only when the owner switched it on. One row at most (<see cref="SingleRowIds.SpeechSetting"/>). The address of the speech
/// service is configured and the local service needs no key, so the row holds neither.
/// </summary>
public class SpeechSetting
{
    public int Id { get; set; }

    public SpeechEngine Engine { get; set; }

    public bool? SpokenReplies { get; set; }

    [MaxLength(FieldLimits.ReplyVoiceLength)]
    public string? ReplyVoice { get; set; }

    public bool? AiCorrection { get; set; }

    public bool? Cleanup { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
