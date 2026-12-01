// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The observer of a linking helper: link steps, the linked account and a failed link go to the link's listener (the wire reason of
/// <c>linkFailed</c> mapped to <see cref="LinkFailureReason"/>); once the supervisor adopted the helper (<see cref="Adopt"/>), states
/// and the end go to the account's own observer and link events are ignored. A helper that ends before it was adopted fails the link
/// as HelperFailed.
/// </summary>
/// <param name="listener">The link's listener</param>
public sealed class LinkObserver(ILinkSessionListener listener) : IHelperSessionObserver
{
    private static readonly Dictionary<string, LinkFailureReason> WireReasons = new(StringComparer.Ordinal)
    {
        [HelperContract.LinkFailedExpired] = LinkFailureReason.Expired,
        [HelperContract.LinkFailedCancelled] = LinkFailureReason.Cancelled,
        [HelperContract.LinkFailedBusinessAccount] = LinkFailureReason.BusinessAccount,
        [HelperContract.LinkFailedAlreadyLinked] = LinkFailureReason.AlreadyLinked,
        [HelperContract.LinkFailedNetworkRefused] = LinkFailureReason.NetworkRefused,
        [HelperContract.LinkFailedOutdated] = LinkFailureReason.Outdated,
    };

    private volatile IHelperSessionObserver? _adoptedBy;
    private volatile bool _failureReported;

    public void Adopt(IHelperSessionObserver target) => _adoptedBy = target;

    public Task OnStateAsync(HelperStateReport report) => _adoptedBy?.OnStateAsync(report) ?? Task.CompletedTask;

    public Task OnLinkStepAsync(HelperLinkStep step) =>
        _adoptedBy is null ? listener.OnStepAsync(step.IsCode, step.LinkData, step.ExpiresUtc) : Task.CompletedTask;

    public Task OnLinkedAsync(LinkedDeviceSelf self) => _adoptedBy is null ? listener.OnLinkedAsync(self) : Task.CompletedTask;

    public Task OnLinkFailedAsync(string reason)
    {
        if (_adoptedBy is not null)
        {
            return Task.CompletedTask;
        }

        _failureReported = true;
        return listener.OnFailedAsync(WireReasons.GetValueOrDefault(reason, LinkFailureReason.HelperFailed));
    }

    public Task OnEndedAsync(HelperSessionEnd end)
    {
        if (_adoptedBy is { } adopted)
        {
            return adopted.OnEndedAsync(end);
        }

        return _failureReported ? Task.CompletedTask : listener.OnFailedAsync(LinkFailureReason.HelperFailed);
    }
}
