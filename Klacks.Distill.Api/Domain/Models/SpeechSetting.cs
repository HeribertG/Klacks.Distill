// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The single row of <c>speech_setting</c>: the engine for speech input, whether answers are read aloud and the voice that reads them
/// (one of <see cref="SpeechVoiceIds.All"/>). No row means the defaults (Application <c>LocalSpeechTarget</c>). One row at most
/// (<see cref="SingleRowIds.SpeechSetting"/>). <see cref="LocalSttUrl"/> and <see cref="ProtectedApiKey"/> map two old columns that
/// are no longer read or written (the address is configured, the local service needs no key); they stay only until the migration
/// that drops the columns.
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
