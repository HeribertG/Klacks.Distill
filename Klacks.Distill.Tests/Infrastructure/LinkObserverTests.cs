// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The link observer reports one failure per link: a helper that names the reason of a failed link and then ends keeps that reason,
/// a helper that ends without naming one fails the link as HelperFailed, and an adopted helper hands its end on.
/// </summary>
[TestFixture]
public class LinkObserverTests
{
    private ILinkSessionListener _listener = null!;
    private LinkObserver _observer = null!;

    [SetUp]
    public void SetUp()
    {
        _listener = Substitute.For<ILinkSessionListener>();
        _observer = new LinkObserver(_listener);
    }

    [Test]
    public async Task A_named_failure_followed_by_the_end_reports_the_named_reason_only()
    {
        await _observer.OnLinkFailedAsync(HelperContract.LinkFailedBusinessAccount);
        await _observer.OnEndedAsync(new HelperSessionEnd(HelperSessionEndKind.Exited, null));

        await _listener.Received(1).OnFailedAsync(LinkFailureReason.BusinessAccount);
        await _listener.DidNotReceive().OnFailedAsync(LinkFailureReason.HelperFailed);
    }

    [Test]
    public async Task An_end_without_a_named_failure_fails_the_link_as_HelperFailed()
    {
        await _observer.OnEndedAsync(new HelperSessionEnd(HelperSessionEndKind.Exited, null));

        await _listener.Received(1).OnFailedAsync(LinkFailureReason.HelperFailed);
    }

    [Test]
    public async Task An_unknown_wire_reason_fails_the_link_as_HelperFailed_once()
    {
        await _observer.OnLinkFailedAsync("somethingNew");
        await _observer.OnEndedAsync(new HelperSessionEnd(HelperSessionEndKind.Exited, null));

        await _listener.Received(1).OnFailedAsync(LinkFailureReason.HelperFailed);
    }

    [Test]
    public async Task After_adoption_the_end_goes_to_the_account_observer_and_not_to_the_link()
    {
        var account = Substitute.For<IHelperSessionObserver>();
        _observer.Adopt(account);
        var end = new HelperSessionEnd(HelperSessionEndKind.Exited, null);

        await _observer.OnLinkFailedAsync(HelperContract.LinkFailedExpired);
        await _observer.OnEndedAsync(end);

        await account.Received(1).OnEndedAsync(end);
        await _listener.DidNotReceiveWithAnyArgs().OnFailedAsync(default);
    }
}
