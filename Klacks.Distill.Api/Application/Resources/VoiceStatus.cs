// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Whether the voice can be used now, and what the owner chose for it.
/// </summary>
/// <param name="Ready">True when the local engine is set up, its address passes the endpoint rule and its service lists the voice
/// model; does not depend on the switch for spoken replies</param>
/// <param name="Reason">Why it is not ready: <c>NotConfigured</c>, <c>VoiceNotInstalled</c>, <c>Unreachable</c>, <c>Refused</c> or
/// <c>BadAnswer</c>, or <c>ModelsInstalling</c> / <c>ModelsInstallRetrying</c> while Distill still installs the models; null when ready</param>
/// <param name="SpokenReplies">Whether answers are read aloud by themselves</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="Models">Where the automatic installation of the speech models stands</param>
public sealed record VoiceStatus(
    bool Ready, SpeechFailureKind? Reason, bool SpokenReplies, string ReplyVoice, SpeechModelInstallState Models);
