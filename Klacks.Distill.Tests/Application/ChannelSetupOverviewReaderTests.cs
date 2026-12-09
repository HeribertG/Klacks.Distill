// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public sealed class ChannelSetupOverviewReaderTests
{
    private static readonly DateTime Chosen = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private readonly IChannelSetupRepository _guides = Substitute.For<IChannelSetupRepository>();
    private readonly ISourceAccountRepository _sources = Substitute.For<ISourceAccountRepository>();
    private readonly IChannelAvailabilityReader _availability = Substitute.For<IChannelAvailabilityReader>();
    private readonly ILlmSettingsRepository _llmSettings = Substitute.For<ILlmSettingsRepository>();

    [SetUp]
    public void SetUp()
    {
        Guide(new ChannelSetupGuide());
        Stats();
        Availability(new Dictionary<SourceKind, ChannelAvailability>());
        DefaultModel(null);
    }

    [Test]
    public async Task The_overview_lists_every_catalogue_kind_in_order_with_its_keys()
    {
        var overview = await Reader().ReadAsync(CancellationToken.None);

        overview.Channels.Select(channel => channel.Kind).ShouldBe(ChannelCatalogue.Entries.Select(entry => entry.Kind));
        overview.Channels[0].NameKey.ShouldBe(ChannelSetupTextKeys.MailName);
        overview.Channels[0].NeedKey.ShouldBe(ChannelSetupTextKeys.MailNeed);
        overview.Channels[0].HelpKey.ShouldBe(ChannelSetupTextKeys.MailHelp);
    }

    [Test]
    public async Task A_kind_with_accounts_carries_the_count_and_is_marked_connected()
    {
        Stats(new SourceKindStat(SourceKind.Slack, 2, Chosen));

        var overview = await Reader().ReadAsync(CancellationToken.None);

        overview.Channels.Single(channel => channel.Kind == SourceKind.Slack).Accounts.ShouldBe(2);
        overview.Channels.Single(channel => channel.Kind == SourceKind.Telegram).Accounts.ShouldBe(0);
    }

    [Test]
    public async Task Chosen_skipped_and_done_are_read_from_the_choices()
    {
        Guide(new ChannelSetupGuide
        {
            State = ChannelSetupState.Guiding,
            Choices =
            [
                Choice(SourceKind.Telegram),
                Choice(SourceKind.Signal, skipped: true),
                Choice(SourceKind.Mastodon),
            ],
        });
        Stats(new SourceKindStat(SourceKind.Mastodon, 1, Chosen.AddMinutes(1)));

        var overview = await Reader().ReadAsync(CancellationToken.None);

        var telegram = overview.Channels.Single(channel => channel.Kind == SourceKind.Telegram);
        telegram.Chosen.ShouldBeTrue();
        telegram.Done.ShouldBeFalse();
        overview.Channels.Single(channel => channel.Kind == SourceKind.Signal).Skipped.ShouldBeTrue();
        overview.Channels.Single(channel => channel.Kind == SourceKind.Mastodon).Done.ShouldBeTrue();
        overview.Channels.Single(channel => channel.Kind == SourceKind.Slack).Chosen.ShouldBeFalse();
        overview.Open.ShouldBe([SourceKind.Telegram]);
        overview.State.ShouldBe(ChannelSetupState.Guiding);
    }

    [Test]
    public async Task The_mail_route_names_every_known_service_by_its_display_name()
    {
        var overview = await Reader().ReadAsync(CancellationToken.None);

        overview.MailRouteServices.ShouldBe(KnownServices.All.Select(service => service.DisplayName));
    }

    [Test]
    public async Task Ai_ready_follows_the_default_model()
    {
        var withoutModel = await Reader().ReadAsync(CancellationToken.None);
        DefaultModel(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "guide-model", ProviderId = "guide-provider", IsEnabled = true, IsDefault = true,
        });
        var withModel = await Reader().ReadAsync(CancellationToken.None);

        withoutModel.AiReady.ShouldBeFalse();
        withModel.AiReady.ShouldBeTrue();
    }

    [Test]
    public async Task Unavailable_kinds_carry_their_reason_and_limit()
    {
        Availability(new Dictionary<SourceKind, ChannelAvailability>
        {
            [SourceKind.WhatsApp] = new(false, ChannelUnavailableReason.HelperMissing, null),
            [SourceKind.Imap] = new(true, null, ChannelSetupTextKeys.MicrosoftMissing),
        });

        var overview = await Reader().ReadAsync(CancellationToken.None);

        var whatsApp = overview.Channels.Single(channel => channel.Kind == SourceKind.WhatsApp);
        whatsApp.Available.ShouldBeFalse();
        whatsApp.Reason.ShouldBe(ChannelUnavailableReason.HelperMissing);
        var mail = overview.Channels.Single(channel => channel.Kind == SourceKind.Imap);
        mail.Available.ShouldBeTrue();
        mail.LimitKey.ShouldBe(ChannelSetupTextKeys.MicrosoftMissing);
    }

    [Test]
    public async Task The_overview_never_carries_a_name_host_or_secret()
    {
        var account = new SourceAccount
        {
            Kind = SourceKind.Imap,
            DisplayName = "secret-display-name-4711",
            Host = "secret-host-4711.example",
            UserName = "secret-user-4711",
            ProtectedSecret = "secret-protected-4711",
            CreatedUtc = Chosen,
        };
        _sources.ListAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(new List<SourceAccount> { account }));
        Stats(new SourceKindStat(SourceKind.Imap, 1, Chosen));

        var json = JsonSerializer.Serialize(await Reader().ReadAsync(CancellationToken.None));

        json.ShouldNotContain(account.DisplayName);
        json.ShouldNotContain(account.Host);
        json.ShouldNotContain(account.UserName);
        json.ShouldNotContain(account.ProtectedSecret);
        await _sources.DidNotReceive().ListAsync(Arg.Any<CancellationToken>());
    }

    private ChannelSetupOverviewReader Reader() => new(
        _guides, _sources, _availability, _llmSettings,
        new SetupPlaybookRunReader(
            new SetupPlaybookRunStore(TimeProvider.System), new SetupPlaybookCatalogue(), Options.Create(new MicrosoftSignInOptions())));

    private void Guide(ChannelSetupGuide guide) =>
        _guides.FindAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(guide));

    private void Stats(params SourceKindStat[] stats) =>
        _sources.ListKindStatsAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<SourceKindStat>>(stats));

    private void Availability(Dictionary<SourceKind, ChannelAvailability> overrides)
    {
        var answers = ChannelCatalogue.Entries.ToDictionary(
            entry => entry.Kind,
            entry => overrides.TryGetValue(entry.Kind, out var answer) ? answer : new ChannelAvailability(true, null, null));
        _availability.ReadAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<SourceKind, ChannelAvailability>>(answers));
    }

    private void DefaultModel(LlmModelSetting? model) =>
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(model));

    private static ChannelSetupChoice Choice(SourceKind kind, bool skipped = false) =>
        new() { Kind = kind, Skipped = skipped, ChosenUtc = Chosen };
}
