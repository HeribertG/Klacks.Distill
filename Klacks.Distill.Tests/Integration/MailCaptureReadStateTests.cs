// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A note of a mail is written with the read state the reader found when it read the message (design D7). The reader is the fake:
/// the messages carry their state as an IMAP reader would set it.
/// </summary>
[TestFixture]
public class MailCaptureReadStateTests
{
    private MailReadStatePipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MailReadStatePipelineRig();
        await _rig.AddAccountAsync();
    }

    [Test]
    public async Task A_mail_already_read_when_it_is_captured_gets_a_read_note_with_both_times()
    {
        _rig.Reader.MessagesByAccount[MailReadStatePipelineRig.AccountId] = [MailReadStatePipelineRig.Mail(10, SourceReadState.Read)];

        await _rig.RunAsync();

        var note = await MailReadStateSeed.ReadAsync(MailReadStatePipelineRig.AccountId, MailReadStatePipelineRig.IdOf(10));
        note.SourceReadState.ShouldBe(SourceReadState.Read);
        note.SourceReadUtc.ShouldBe(note.CreatedUtc);
        note.SourceCheckedUtc.ShouldBe(note.CreatedUtc);
    }

    [Test]
    public async Task A_mail_unread_when_it_is_captured_gets_an_unread_note_without_a_read_time()
    {
        _rig.Reader.MessagesByAccount[MailReadStatePipelineRig.AccountId] = [MailReadStatePipelineRig.Mail(10, SourceReadState.Unread)];

        await _rig.RunAsync();

        var note = await MailReadStateSeed.ReadAsync(MailReadStatePipelineRig.AccountId, MailReadStatePipelineRig.IdOf(10));
        note.SourceReadState.ShouldBe(SourceReadState.Unread);
        note.SourceReadUtc.ShouldBeNull();
        note.SourceCheckedUtc.ShouldBe(note.CreatedUtc);
    }

    [Test]
    public async Task A_mail_whose_state_was_not_asked_stays_unknown_without_times()
    {
        _rig.Reader.MessagesByAccount[MailReadStatePipelineRig.AccountId] = [MailReadStatePipelineRig.Mail(10)];

        await _rig.RunAsync();

        var note = await MailReadStateSeed.ReadAsync(MailReadStatePipelineRig.AccountId, MailReadStatePipelineRig.IdOf(10));
        note.SourceReadState.ShouldBe(SourceReadState.Unknown);
        note.SourceReadUtc.ShouldBeNull();
        note.SourceCheckedUtc.ShouldBeNull();
    }
}
