// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A link that ends after its helper reported the linked device (cancelled by the owner, expired, or ended because Distill stops)
/// unlinks that device instead of cancelling the link, so no device is left at the network; a link that has not reached that point
/// is cancelled. Either way the link ends with its reason, its helper is ended and its folder deleted.
/// </summary>
[TestFixture]
public class LinkedDeviceLinkEndingTests
{
    private ILinkedDeviceHelpers _helpers = null!;
    private ILinkedDeviceLinkSession _session = null!;
    private InMemoryPendingLinkStore _store = null!;
    private ManualTimeProvider _clock = null!;
    private LinkedDeviceLinking _linking = null!;

    public enum Ending
    {
        Cancel,
        Expiry,
        DistillStops,
    }

    [SetUp]
    public void SetUp()
    {
        _helpers = Substitute.For<ILinkedDeviceHelpers>();
        _session = Substitute.For<ILinkedDeviceLinkSession>();
        _helpers.StartLinkSessionAsync(Arg.Any<LinkSessionRequest>(), Arg.Any<ILinkSessionListener>(), Arg.Any<CancellationToken>())
            .Returns(new LinkSessionOpening(_session, null));
        _store = new InMemoryPendingLinkStore();
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        _linking = new LinkedDeviceLinking(
            Substitute.For<IServiceScopeFactory>(), _helpers, _store, Substitute.For<ISecretProtector>(), new MailboxCreationLock(),
            new LinkedDeviceLock(_clock), _clock, new CapturingLogger<LinkedDeviceLinking>(new LogCapture()));
    }

    [TearDown]
    public async Task TearDown() => await _session.DisposeAsync();

    [TestCase(Ending.Cancel, LinkFailureReason.Cancelled)]
    [TestCase(Ending.Expiry, LinkFailureReason.Expired)]
    [TestCase(Ending.DistillStops, LinkFailureReason.Cancelled)]
    public async Task A_link_that_ends_after_the_phone_linked_the_device_unlinks_it_instead_of_cancelling(Ending ending, LinkFailureReason reason)
    {
        var link = _store.Find((await StartAsync()).LinkId!.Value)!;
        link.MarkLinked();

        await EndAsync(ending, link.Id);

        await _session.Received(1).UnlinkAsync(Arg.Any<CancellationToken>());
        await _session.DidNotReceive().CancelAsync();
        await _session.Received(1).DisposeAsync();
        _helpers.Received(1).EndLink(link.AccountId, link.Id);
        (link.Phase, link.FailureReason).ShouldBe((LinkPhase.Failed, reason));
    }

    [TestCase(Ending.Cancel)]
    [TestCase(Ending.Expiry)]
    [TestCase(Ending.DistillStops)]
    public async Task A_link_that_ends_before_the_phone_linked_the_device_is_cancelled(Ending ending)
    {
        var link = _store.Find((await StartAsync()).LinkId!.Value)!;

        await EndAsync(ending, link.Id);

        await _session.Received(1).CancelAsync();
        await _session.DidNotReceive().UnlinkAsync(Arg.Any<CancellationToken>());
    }

    private async Task EndAsync(Ending ending, Guid linkId)
    {
        switch (ending)
        {
            case Ending.Cancel:
                (await _linking.CancelAsync(linkId)).ShouldBeTrue();
                break;
            case Ending.Expiry:
                _clock.Advance(TimeSpan.FromSeconds(LinkedDeviceDefaults.LinkExpirySignalSeconds));
                await _linking.SweepAsync();
                break;
            default:
                await _linking.EndAllAsync();
                break;
        }
    }

    private Task<StartLinkOutcome> StartAsync() =>
        _linking.StartAsync(new StartLinkInput { Network = HelperNetwork.Signal, Method = LinkMethod.Qr }, CancellationToken.None);
}
