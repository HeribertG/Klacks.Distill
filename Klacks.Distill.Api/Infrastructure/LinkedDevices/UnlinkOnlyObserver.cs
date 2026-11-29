// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The observer of a helper started only for an unlink: it ignores every state, link step and end.
/// </summary>
internal sealed class UnlinkOnlyObserver : IHelperSessionObserver
{
    public Task OnStateAsync(HelperStateReport report) => Task.CompletedTask;

    public Task OnLinkStepAsync(HelperLinkStep step) => Task.CompletedTask;

    public Task OnLinkedAsync(LinkedDeviceSelf self) => Task.CompletedTask;

    public Task OnLinkFailedAsync(string reason) => Task.CompletedTask;

    public Task OnEndedAsync(HelperSessionEnd end) => Task.CompletedTask;
}
