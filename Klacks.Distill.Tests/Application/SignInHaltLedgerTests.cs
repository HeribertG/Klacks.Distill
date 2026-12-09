// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The count of rejected sign-ins per mailbox: the third rejection halts, a halted mailbox may not be tried again until the owner
/// releases exactly one try, a rejection after the release halts again, and a success forgets the count. The mailbox is the user
/// name and the host, whatever their case, so deleting and adding the account again does not reset it.
/// </summary>
[TestFixture]
public class SignInHaltLedgerTests
{
    private static readonly string Key = SignInHaltLedger.KeyOf("anna@example.org", "imap.example.org");

    private SignInHaltLedger _ledger = null!;

    [SetUp]
    public void SetUp() => _ledger = new SignInHaltLedger();

    private void RejectThreeTimes()
    {
        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Counted);
        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Counted);
        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Halted);
    }

    [Test]
    public void The_third_rejection_halts_and_no_further_try_is_allowed()
    {
        _ledger.MayTry(Key).ShouldBeTrue();
        RejectThreeTimes();

        _ledger.MayTry(Key).ShouldBeFalse();
        _ledger.MayTry(Key).ShouldBeFalse();
        _ledger.IsHalted(Key).ShouldBeTrue();
    }

    [Test]
    public void A_release_allows_exactly_one_more_try()
    {
        RejectThreeTimes();

        _ledger.Release(Key).ShouldBeTrue();

        _ledger.MayTry(Key).ShouldBeTrue();
        _ledger.MayTry(Key).ShouldBeFalse();
    }

    [Test]
    public void A_rejection_after_the_release_is_reported_as_a_rejection_and_halts_again()
    {
        RejectThreeTimes();
        _ledger.Release(Key);
        _ledger.MayTry(Key);

        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Counted);

        _ledger.MayTry(Key).ShouldBeFalse();
    }

    [Test]
    public void A_success_forgets_the_rejections()
    {
        _ledger.Rejected(Key);
        _ledger.Rejected(Key);

        _ledger.Succeeded(Key);

        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Counted);
        _ledger.Rejected(Key).ShouldBe(SignInRejectionOutcome.Counted);
        _ledger.MayTry(Key).ShouldBeTrue();
    }

    [Test]
    public void Releasing_a_mailbox_that_is_not_halted_does_nothing()
    {
        _ledger.Rejected(Key);

        _ledger.Release(Key).ShouldBeFalse();
    }

    [Test]
    public void The_mailbox_is_the_user_name_and_the_host_whatever_the_case_and_the_account()
    {
        SignInHaltLedger.KeyOf(" Anna@Example.org ", "IMAP.example.org").ShouldBe(Key);
        SignInHaltLedger.KeyOf("anna@example.org", "imap.other.example").ShouldNotBe(Key);
    }

    [Test]
    public void Another_mailbox_is_counted_on_its_own()
    {
        RejectThreeTimes();

        _ledger.MayTry(SignInHaltLedger.KeyOf("ben@example.org", "imap.example.org")).ShouldBeTrue();
    }
}
