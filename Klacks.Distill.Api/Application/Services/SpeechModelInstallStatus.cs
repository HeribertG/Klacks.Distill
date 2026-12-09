// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one shared answer to "where does the automatic installation of the speech models stand", written by the installer and read by
/// the speech routes (one instance for the whole application). It starts as <see cref="SpeechModelInstallState.Installing"/>: until
/// the first check after a start, a missing model is assumed to be on its way. <see cref="Explain"/> turns a refusal of the speech
/// service that a missing model causes into the calm kind the page shows while the models are still coming.
/// </summary>
public sealed class SpeechModelInstallStatus
{
    private volatile int _current = (int)SpeechModelInstallState.Installing;

    public SpeechModelInstallState Current => (SpeechModelInstallState)_current;

    /// <param name="state">The new state</param>
    public void Set(SpeechModelInstallState state) => _current = (int)state;

    /// <summary>
    /// The kind to report for a failure of the speech service: a refusal or a missing voice while the models are being installed is
    /// <see cref="SpeechFailureKind.ModelsInstalling"/>, after a failed installation <see cref="SpeechFailureKind.ModelsInstallRetrying"/>;
    /// any other kind, and any kind once the models are ready, stays as it is.
    /// </summary>
    /// <param name="kind">The kind the speech service caused</param>
    public SpeechFailureKind Explain(SpeechFailureKind kind)
    {
        if (kind is not (SpeechFailureKind.Refused or SpeechFailureKind.VoiceNotInstalled))
        {
            return kind;
        }

        return Current switch
        {
            SpeechModelInstallState.Installing => SpeechFailureKind.ModelsInstalling,
            SpeechModelInstallState.FailedWillRetry => SpeechFailureKind.ModelsInstallRetrying,
            _ => kind,
        };
    }
}
