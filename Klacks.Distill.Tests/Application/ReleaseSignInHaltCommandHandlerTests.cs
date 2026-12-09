// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The owner's deliberate release of the sign-in halt: an unknown account and a mailbox that is not halted release nothing, and a
/// halted mailbox gets exactly one more try.
/// </summary>
[TestFixture]
public class ReleaseSignInHaltCommandHandlerTests
{
    private ISourceAccountRepository _repository = null!;
    private SignInHaltLedger _halts = null!;
    private SourceAccount _mailbox = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ISourceAccountRepository>();
        _halts = new SignInHaltLedger();
        _mailbox = new SourceAccount { Id = Guid.NewGuid(), UserName = "anna@example.org", Host = "imap.example.org" };
        _repository.FindAsync(_mailbox.Id, Arg.Any<CancellationToken>()).Returns(_mailbox);
    }

    private Task<ReleaseSignInHaltResult> ReleaseAsync(Guid id) =>
        new ReleaseSignInHaltCommandHandler(_repository, _halts, NullLogger<ReleaseSignInHaltCommandHandler>.Instance)
            .Handle(new ReleaseSignInHaltCommand(id), CancellationToken.None);

    [Test]
    public async Task An_unknown_account_is_reported()
    {
        (await ReleaseAsync(Guid.NewGuid())).ShouldBe(ReleaseSignInHaltResult.UnknownAccount);
    }

    [Test]
    public async Task A_mailbox_that_is_not_halted_is_not_released()
    {
        _halts.Rejected(SignInHaltLedger.KeyOf(_mailbox.UserName, _mailbox.Host));

        (await ReleaseAsync(_mailbox.Id)).ShouldBe(ReleaseSignInHaltResult.NotHalted);
    }

    [Test]
    public async Task A_halted_mailbox_gets_exactly_one_more_try()
    {
        var key = SignInHaltLedger.KeyOf(_mailbox.UserName, _mailbox.Host);
        for (var attempt = 0; attempt < SignInHaltDefaults.RejectionLimit; attempt++)
        {
            _halts.Rejected(key);
        }

        (await ReleaseAsync(_mailbox.Id)).ShouldBe(ReleaseSignInHaltResult.Released);

        _halts.MayTry(key).ShouldBeTrue();
        _halts.MayTry(key).ShouldBeFalse();
    }
}
