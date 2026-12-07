// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public sealed class ChannelAvailabilityReaderTests
{
    private const string ValidClientId = "00000000-0000-0000-0000-000000000001";

    private readonly ILinkedDeviceHelpers _helpers = Substitute.For<ILinkedDeviceHelpers>();

    [Test]
    public async Task Every_catalogue_kind_gets_an_answer()
    {
        Helpers(Available(HelperNetwork.WhatsApp), Available(HelperNetwork.Signal));

        var answers = await Reader(ValidClientId).ReadAsync(CancellationToken.None);

        answers.Keys.ShouldBe(ChannelCatalogue.Entries.Select(entry => entry.Kind), ignoreOrder: true);
    }

    [TestCase(HelperUnavailableReason.NotConfigured, ChannelUnavailableReason.HelperMissing)]
    [TestCase(HelperUnavailableReason.PathNotAbsolute, ChannelUnavailableReason.HelperMissing)]
    [TestCase(HelperUnavailableReason.FileMissing, ChannelUnavailableReason.HelperMissing)]
    [TestCase(HelperUnavailableReason.HashMismatch, ChannelUnavailableReason.HelperRejected)]
    [TestCase(HelperUnavailableReason.NoHello, ChannelUnavailableReason.HelperRejected)]
    [TestCase(HelperUnavailableReason.Writable, ChannelUnavailableReason.HelperRejected)]
    public async Task A_helper_that_cannot_run_makes_its_kind_unavailable_with_the_grouped_reason(
        HelperUnavailableReason helperReason, ChannelUnavailableReason expected)
    {
        Helpers(Unavailable(HelperNetwork.WhatsApp, helperReason), Available(HelperNetwork.Signal));

        var answers = await Reader(ValidClientId).ReadAsync(CancellationToken.None);

        answers[SourceKind.WhatsApp].Available.ShouldBeFalse();
        answers[SourceKind.WhatsApp].Reason.ShouldBe(expected);
        answers[SourceKind.Signal].Available.ShouldBeTrue();
    }

    [Test]
    public async Task A_helper_missing_from_the_list_counts_as_missing()
    {
        Helpers(Available(HelperNetwork.WhatsApp));

        var answers = await Reader(ValidClientId).ReadAsync(CancellationToken.None);

        answers[SourceKind.Signal].Reason.ShouldBe(ChannelUnavailableReason.HelperMissing);
    }

    [Test]
    public async Task Mail_stays_available_without_the_microsoft_app_but_carries_the_limitation()
    {
        Helpers(Available(HelperNetwork.WhatsApp), Available(HelperNetwork.Signal));

        var withApp = await Reader(ValidClientId).ReadAsync(CancellationToken.None);
        var withoutApp = await Reader(string.Empty).ReadAsync(CancellationToken.None);

        withApp[SourceKind.Imap].LimitKey.ShouldBeNull();
        withoutApp[SourceKind.Imap].Available.ShouldBeTrue();
        withoutApp[SourceKind.Imap].LimitKey.ShouldBe(ChannelSetupTextKeys.MicrosoftMissing);
    }

    private ChannelAvailabilityReader Reader(string clientId) =>
        new(_helpers, Options.Create(new MicrosoftSignInOptions { ClientId = clientId }));

    private void Helpers(params LinkedDeviceHelperInfo[] helpers) =>
        _helpers.ListHelpersAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<LinkedDeviceHelperInfo>>(helpers));

    private static LinkedDeviceHelperInfo Available(HelperNetwork network) => new(network, true, null, null, null, null, false);

    private static LinkedDeviceHelperInfo Unavailable(HelperNetwork network, HelperUnavailableReason reason) =>
        new(network, false, reason, null, null, null, false);
}
