// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why speech input did not produce text (and, in the status answer, why it is not ready). <c>NotConfigured</c>: no engine, or no
/// address; <c>Busy</c>: the speech service is busy, try again later; <c>Unreachable</c>: no answer (refused, not found, TLS failure,
/// timed out); <c>Refused</c>: the service answered with an error status (wrong key, not allowed, failed, redirected);
/// <c>BadAnswer</c>: the service answered success but with something that is no usable transcription. The answer of the service is
/// never handed on. <c>VoiceNotInstalled</c>: the speech service runs but the voice model is not installed (spoken replies only).
/// <c>ModelsInstalling</c>: the service refused because its models are still being installed by Distill; <c>ModelsInstallRetrying</c>:
/// the installation failed and Distill tries again by itself.
/// </summary>
public enum SpeechFailureKind
{
    NotConfigured = 0,
    Busy = 1,
    Unreachable = 2,
    Refused = 3,
    BadAnswer = 4,
    VoiceNotInstalled = 5,
    ModelsInstalling = 6,
    ModelsInstallRetrying = 7,
}
