// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The state of the automatic model installation for tests that are not about it: the models are ready, so a failure of the speech
/// service keeps its own kind.
/// </summary>
internal static class ReadyModels
{
    internal static SpeechModelInstallStatus Create()
    {
        var status = new SpeechModelInstallStatus();
        status.Set(SpeechModelInstallState.Ready);
        return status;
    }
}
