// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where the automatic installation of the speech models stands. <c>Installing</c>: not yet known to be complete (also before the
/// first check after a start) or a model is being downloaded; <c>Ready</c>: the speech service lists both models;
/// <c>FailedWillRetry</c>: the speech service did not answer or refused an installation, Distill tries again by itself;
/// <c>NotNeeded</c>: speech is switched off.
/// </summary>
public enum SpeechModelInstallState
{
    Installing = 0,
    Ready = 1,
    FailedWillRetry = 2,
    NotNeeded = 3,
}
