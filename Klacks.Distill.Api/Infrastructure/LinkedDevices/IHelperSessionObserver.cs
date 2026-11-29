// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Receives what a session learns: every state, the steps and the end of a link, and the end of the session (exactly once).
/// </summary>
public interface IHelperSessionObserver
{
    Task OnStateAsync(HelperStateReport report);

    Task OnLinkStepAsync(HelperLinkStep step);

    Task OnLinkedAsync(LinkedDeviceSelf self);

    Task OnLinkFailedAsync(string reason);

    Task OnEndedAsync(HelperSessionEnd end);
}
