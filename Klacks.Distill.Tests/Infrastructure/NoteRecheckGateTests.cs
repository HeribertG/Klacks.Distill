// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Mail;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class NoteRecheckGateTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public void A_held_account_passes_no_note_until_its_hold_ends_and_other_accounts_pass()
    {
        var gate = new NoteRecheckGate();
        gate.HoldAccount(Account, Now);

        gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(10), out var wait).ShouldBeFalse();
        gate.TryEnter(Guid.NewGuid(), Guid.NewGuid(), Now.AddSeconds(10), out _).ShouldBeTrue();
        gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin), out _).ShouldBeTrue();

        wait.ShouldBe(NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin - 10);
    }

    [Test]
    public void One_note_passes_once_per_its_seconds_and_the_refusal_names_the_remaining_wait()
    {
        var gate = new NoteRecheckGate();
        var note = Guid.NewGuid();

        gate.TryEnter(Account, note, Now, out var first).ShouldBeTrue();
        gate.TryEnter(Account, note, Now.AddSeconds(5), out var wait).ShouldBeFalse();
        gate.TryEnter(Account, note, Now.AddSeconds(NoteRecheckDefaults.MinSecondsPerNote), out _).ShouldBeTrue();

        first.ShouldBe(0);
        wait.ShouldBe(NoteRecheckDefaults.MinSecondsPerNote - 5);
    }

    [Test]
    public void All_notes_together_pass_at_most_the_window_budget_and_a_refusal_is_not_counted()
    {
        var gate = new NoteRecheckGate();
        for (var index = 0; index < NoteRecheckDefaults.MaxPerWindow; index++)
        {
            gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(index), out _).ShouldBeTrue();
        }

        gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(NoteRecheckDefaults.MaxPerWindow), out var wait).ShouldBeFalse();
        gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(NoteRecheckDefaults.MaxPerWindow + 1), out _).ShouldBeFalse();
        gate.TryEnter(Account, Guid.NewGuid(), Now.AddSeconds(NoteRecheckDefaults.WindowSeconds), out _).ShouldBeTrue();

        wait.ShouldBe(NoteRecheckDefaults.WindowSeconds - NoteRecheckDefaults.MaxPerWindow);
    }

    [Test]
    public void A_wait_is_never_shorter_than_one_second()
    {
        var gate = new NoteRecheckGate();
        var note = Guid.NewGuid();
        gate.TryEnter(Account, note, Now, out _);

        gate.TryEnter(Account, note, Now.AddSeconds(NoteRecheckDefaults.MinSecondsPerNote).AddMilliseconds(-1), out var wait).ShouldBeFalse();

        wait.ShouldBe(1);
    }
}
