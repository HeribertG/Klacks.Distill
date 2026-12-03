// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The rule that decides what becomes of the reference of an expired note (or of an old reference without a note): a chat reference
/// is removed once its message is older than the retention floor (no chat reader takes such a message again), otherwise only its note
/// goes; a mail reference is removed only when the mailbox position proves it will not be fetched again, otherwise it is kept bare.
/// The kind of the account decides chat or mail, never the platform.
/// </summary>
[TestFixture]
public class NotePurgeRuleTests
{
    private const long StoredValidity = 7;
    private const string ChatExternalId = "D0DM00001:1795766400.000001";

    private static readonly DateTime Floor = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(SourceKind.Slack)]
    [TestCase(SourceKind.Telegram)]
    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public void A_chat_reference_older_than_the_floor_is_removed_whatever_the_position_says(SourceKind kind)
    {
        var candidate = Chat(kind, Floor) with { AccountUidValidity = StoredValidity, AccountLastSeenUid = 0 };

        NotePurgeRule.ActionFor(candidate, Floor).ShouldBe(PurgeAction.Remove);
    }

    [TestCase(SourceKind.Slack)]
    [TestCase(SourceKind.Telegram)]
    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public void A_chat_reference_not_yet_older_than_the_floor_keeps_itself_and_loses_only_its_note(SourceKind kind)
    {
        NotePurgeRule.ActionFor(Chat(kind, Floor.AddSeconds(1)), Floor).ShouldBe(PurgeAction.DeleteNoteOnly);
    }

    [TestCase(SourceKind.Slack)]
    [TestCase(SourceKind.Telegram)]
    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public void A_chat_reference_is_never_bared(SourceKind kind)
    {
        foreach (var received in new[] { Floor.AddDays(-1), Floor, Floor.AddDays(1) })
        {
            NotePurgeRule.ActionFor(Chat(kind, received), Floor).ShouldNotBe(PurgeAction.Bare);
        }
    }

    [TestCase(10L, 10L, PurgeAction.Remove)]
    [TestCase(9L, 10L, PurgeAction.Remove)]
    [TestCase(11L, 10L, PurgeAction.Bare)]
    [TestCase(1L, 0L, PurgeAction.Bare)]
    [TestCase(42L, 41L, PurgeAction.Bare)]
    public void A_mail_reference_is_removed_only_when_the_position_has_reached_its_uid(long uid, long lastSeen, PurgeAction expected)
    {
        NotePurgeRule.ActionFor(Mail($"{StoredValidity}:{uid}", StoredValidity, lastSeen), Floor).ShouldBe(expected);
    }

    [Test]
    public void A_mail_reference_far_older_than_the_floor_is_still_bared_beyond_the_position()
    {
        var candidate = Mail("7:11", StoredValidity, 10) with { ReceivedUtc = Floor.AddYears(-1) };

        NotePurgeRule.ActionFor(candidate, Floor).ShouldBe(PurgeAction.Bare);
    }

    [Test]
    public void A_mail_reference_of_an_earlier_uid_validity_is_removed_even_without_a_position()
    {
        NotePurgeRule.ActionFor(Mail("6:50", StoredValidity, null), Floor).ShouldBe(PurgeAction.Remove);
    }

    [Test]
    public void A_mail_reference_of_the_stored_validity_is_bared_while_the_account_has_no_position()
    {
        NotePurgeRule.ActionFor(Mail("7:5", StoredValidity, null), Floor).ShouldBe(PurgeAction.Bare);
    }

    [Test]
    public void A_mail_reference_is_bared_while_the_account_stored_no_uid_validity()
    {
        NotePurgeRule.ActionFor(Mail("7:5", null, 100), Floor).ShouldBe(PurgeAction.Bare);
    }

    [TestCase("not-an-id")]
    [TestCase("7:0")]
    [TestCase("7:abc")]
    [TestCase("")]
    public void A_mail_reference_whose_external_id_does_not_parse_is_bared(string externalId)
    {
        NotePurgeRule.ActionFor(Mail(externalId, StoredValidity, 100), Floor).ShouldBe(PurgeAction.Bare);
    }

    [Test]
    public void The_result_of_a_run_adds_up_and_none_is_empty()
    {
        var total = NotePurgeResult.None + new NotePurgeResult(2, 1, 1) + new NotePurgeResult(3, 3, 0);

        total.ShouldBe(new NotePurgeResult(5, 4, 1));
        total.IsEmpty.ShouldBeFalse();
        NotePurgeResult.None.IsEmpty.ShouldBeTrue();
    }

    private static PurgeCandidate Chat(SourceKind kind, DateTime receivedUtc) =>
        new(Guid.NewGuid(), ProcessingState.Distilled, kind, ChatExternalId, receivedUtc, true, null, null);

    private static PurgeCandidate Mail(string externalId, long? accountValidity, long? accountLastSeen) =>
        new(Guid.NewGuid(), ProcessingState.Distilled, SourceKind.Imap, externalId, Floor, true, accountValidity, accountLastSeen);
}
