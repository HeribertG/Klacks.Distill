// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The intake on the test database: a valid line becomes one reference and one NotifyOnly note in one commit, excluded from AI, with
/// the preview only while allowed; duplicates, rule breaks, a network that does not fit the account, the bot switch, the retention
/// floor, disappearing and restricted messages, and deletions by the sender, each with its outcome. No model is ever called.
/// </summary>
[TestFixture]
public class LinkedDeviceIntakeTests
{
    private IntakeHarness _harness = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _harness = new IntakeHarness();
    }

    [Test]
    public async Task A_valid_direct_message_is_stored_as_one_reference_and_one_note_excluded_from_ai()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Stored);

        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        (reference.Platform, reference.ExcludedFromAi, reference.SenderAddress, reference.SenderName, reference.Subject, reference.ChatContext)
            .ShouldBe((MessagePlatform.WhatsApp, true, LinkedDeviceTestData.AnnaKey, LinkedDeviceTestData.AnnaName, LinkedDeviceTestData.AnnaName, ChatContext.DirectMessage));
        reference.ReceivedUtc.ShouldBe(LinkedDeviceTestData.Direct(1).ReceivedUtc);
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        (note.WithoutAi, note.GistKind, note.Notice, note.Importance, note.Kind)
            .ShouldBe((true, NoteGistKind.Preview, NoteNotice.None, NotifyOnlyDefaults.AddressedImportance, NoteKind.Notification));
        note.Gist.ShouldContain(LinkedDeviceTestData.PreviewMarker);
        _harness.Distiller.Messages.ShouldBeEmpty();
        _harness.BulkChecker.CheckedUids.ShouldBeEmpty();
        (await check.LlmUsageDays.CountAsync()).ShouldBe(0);
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_duplicate_external_id_is_acked_and_noted_once()
    {
        var account = await IntakeHarness.SeedAsync();
        var outcomes = new List<LinkedDeviceIntakeOutcome>();
        foreach (var seq in new long[] { 1, 2 })
        {
            var (intake, context) = _harness.Create();
            await using var _ = context;
            outcomes.Add(await intake.HandleAsync(
                account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { Seq = seq }, CancellationToken.None));
        }

        outcomes.ShouldBe([LinkedDeviceIntakeOutcome.Stored, LinkedDeviceIntakeOutcome.Duplicate]);
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_line_whose_network_does_not_match_the_account_kind_is_refused_before_anything_is_stored()
    {
        var account = await IntakeHarness.SeedAsync(SourceKind.Signal);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Invalid);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
        _harness.Logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.NetworkMismatch, StringComparison.Ordinal));
    }

    [TestCase(HelperFaultCodes.FromMe)]
    [TestCase(HelperFaultCodes.BadContext)]
    [TestCase(HelperFaultCodes.BadKey)]
    [TestCase(HelperFaultCodes.BadExternalId)]
    public async Task Lines_that_break_a_rule_are_nacked_invalid_and_store_nothing(string fault)
    {
        var account = await IntakeHarness.SeedAsync();
        var line = LinkedDeviceTestData.Direct(1);
        line = fault switch
        {
            HelperFaultCodes.FromMe => line with { FromMe = true },
            HelperFaultCodes.BadContext => line with { Context = ChatContext.Mention },
            HelperFaultCodes.BadKey => line with { SenderKey = "4915112345678" },
            _ => line with { ExternalId = "4915112345678@s.whatsapp.net:1" },
        };
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, line, CancellationToken.None)).ShouldBe(LinkedDeviceIntakeOutcome.Invalid);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
        _harness.Logs.Messages.ShouldContain(message => message.Contains(fault, StringComparison.Ordinal));
        _harness.Logs.AllText.ShouldNotContain(text => text.Contains(LinkedDeviceTestData.PreviewMarker, StringComparison.Ordinal)
            || text.Contains(LinkedDeviceTestData.AnnaName, StringComparison.Ordinal)
            || text.Contains(LinkedDeviceTestData.AnnaKey, StringComparison.Ordinal));
    }

    [TestCase(true, false, false, NoteNotice.DisappearingOrViewOnce)]
    [TestCase(false, true, false, NoteNotice.DisappearingOrViewOnce)]
    [TestCase(false, false, true, NoteNotice.PreviewRestrictedBySender)]
    public async Task A_forbidden_preview_is_dropped_and_the_line_stored_without_text(
        bool disappearing, bool viewOnce, bool restricted, NoteNotice notice)
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp,
                LinkedDeviceTestData.Direct(1) with { Disappearing = disappearing, ViewOnce = viewOnce, Restricted = restricted },
                CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Stored);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        (note.GistKind, note.Notice).ShouldBe((NoteGistKind.Template, notice));
        note.Gist.ShouldNotContain(LinkedDeviceTestData.PreviewMarker);
        if (notice == NoteNotice.DisappearingOrViewOnce)
        {
            note.Gist.ShouldBe(string.Format(NotifyOnlyNoteTexts.EphemeralGerman, LinkedDeviceTestData.AnnaName, LinkedDeviceTestData.AnnaName));
        }

        _harness.Logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.ForbiddenPreview, StringComparison.Ordinal));
    }

    [Test]
    public async Task With_the_preview_switch_off_no_text_is_stored()
    {
        var account = await IntakeHarness.SeedAsync(previewEnabled: false);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.GistKind.ShouldBe(NoteGistKind.Template);
        note.Gist.ShouldNotContain(LinkedDeviceTestData.PreviewMarker);
    }

    [Test]
    public async Task A_message_without_text_gets_its_label_key()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        await intake.HandleAsync(account, HelperNetwork.WhatsApp,
            LinkedDeviceTestData.Direct(1) with { PreviewText = null, ContentLabel = NotifyPreviewLabels.Photo }, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        (note.GistKind, note.Gist).ShouldBe((NoteGistKind.ContentLabel, NotifyPreviewLabels.Photo));
    }

    [Test]
    public async Task A_bot_line_while_bots_are_off_is_acked_without_a_reference()
    {
        var account = await IntakeHarness.SeedAsync(includeBots: false);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { SenderIsBot = true }, CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.DroppedByRule);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_bot_line_while_bots_are_on_is_stored_as_from_a_bot()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { SenderIsBot = true }, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).SenderIsBot.ShouldBeTrue();
    }

    [Test]
    public async Task A_line_for_a_disabled_account_is_account_gone()
    {
        var account = await IntakeHarness.SeedAsync(enabled: false);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.AccountGone);
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_group_mention_stores_the_group_label_as_subject()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Mention(1), CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        (reference.Subject, reference.ChatContext).ShouldBe((LinkedDeviceTestData.GroupLabel, ChatContext.Mention));
    }

    [Test]
    public async Task A_line_at_the_retention_floor_is_acked_and_stores_nothing()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { ReceivedUtc = Floor }, CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.TooOld);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
        _harness.Logs.AllText.ShouldNotContain(text => text.Contains(LinkedDeviceTestData.PreviewMarker, StringComparison.Ordinal)
            || text.Contains(LinkedDeviceTestData.AnnaName, StringComparison.Ordinal)
            || text.Contains(LinkedDeviceTestData.AnnaKey, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_line_one_second_after_the_floor_is_stored()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.HandleAsync(
                account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { ReceivedUtc = Floor.AddSeconds(1) }, CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Stored);

        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_too_old_line_is_too_old_before_the_bot_rule_and_before_the_duplicate_check()
    {
        var botsOff = await IntakeHarness.SeedAsync(includeBots: false);
        var (botIntake, botContext) = _harness.Create();
        await using (botContext)
        {
            (await botIntake.HandleAsync(
                    botsOff, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { SenderIsBot = true, ReceivedUtc = Floor },
                    CancellationToken.None))
                .ShouldBe(LinkedDeviceIntakeOutcome.TooOld);
        }

        var account = await IntakeHarness.SeedAsync(SourceKind.Signal);
        var line = LinkedDeviceTestData.SignalDirect(1);
        var (first, firstContext) = _harness.Create();
        await using (firstContext)
        {
            (await first.HandleAsync(account, HelperNetwork.Signal, line, CancellationToken.None)).ShouldBe(LinkedDeviceIntakeOutcome.Stored);
        }

        var (second, secondContext) = _harness.Create();
        await using var _ = secondContext;
        (await second.HandleAsync(account, HelperNetwork.Signal, line with { Seq = 2, ReceivedUtc = Floor }, CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.TooOld);

        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_revoked_message_loses_its_preview_and_gets_the_deleted_notice()
    {
        var account = await IntakeHarness.SeedAsync();
        var line = LinkedDeviceTestData.Direct(1);
        var (intake, context) = _harness.Create();
        await using var _ = context;
        await intake.HandleAsync(account, HelperNetwork.WhatsApp, line, CancellationToken.None);

        (await intake.RevokeAsync(account, HelperNetwork.WhatsApp, line.ExternalId, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        (note.GistKind, note.Notice).ShouldBe((NoteGistKind.Template, NoteNotice.DeletedBySender));
        note.Gist.ShouldNotContain(LinkedDeviceTestData.PreviewMarker);
    }

    [Test]
    public async Task A_revoked_line_for_an_unknown_id_changes_nothing()
    {
        var account = await IntakeHarness.SeedAsync();
        var (intake, context) = _harness.Create();
        await using var _ = context;

        (await intake.RevokeAsync(account, HelperNetwork.WhatsApp, $"{LinkedDeviceTestData.AnnaKey}:NOPE1", CancellationToken.None)).ShouldBeFalse();
        (await intake.RevokeAsync(account, HelperNetwork.WhatsApp, "not-an-id", CancellationToken.None)).ShouldBeFalse();

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
        _harness.Logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.RevokedUnknown, StringComparison.Ordinal));
    }

    private static DateTime Floor => IntakeHarness.Now.AddDays(-PipelineDefaults.NoteRetentionDays);
}
