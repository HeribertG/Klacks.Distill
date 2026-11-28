// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a Microsoft device code sign-in and holds it with its device code; the answer carries only what the user needs. The name of
/// a new account is cleaned by <see cref="AccountDisplayNameRule"/>; one that is empty after cleaning is refused first, before
/// anything is looked up, reserved or sent to Microsoft. Without a
/// configured client id nothing is sent to Microsoft; a new account for a mailbox that already has an account (any kind, same mail
/// server, user name compared without case) is refused before Microsoft is asked. When Microsoft rejects the configured application
/// itself, the result says so, apart from an outage. A place in the store is reserved before Microsoft is asked, so a full store
/// refuses without a device code request; the place is given back when Microsoft gives no codes, on an error or on cancellation. The interval is at least one second and the lifetime at most fifteen minutes,
/// whatever Microsoft answers. An open-link sign-in (<see cref="MicrosoftSignInPurpose.OpenLinks"/>) asks Microsoft only for the Graph
/// scope and is refused before Microsoft is asked while the mailbox needs a new sign-in.
/// </summary>
/// <param name="repository">Finds the account whose sign-in is renewed and the accounts that already read the mailbox</param>
/// <param name="tokenClient">Asks Microsoft for the codes</param>
/// <param name="pendingSignIns">Holds the sign-in until it ends</param>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="clock">Start time of the sign-in</param>
/// <param name="logger">Logs a sign-in that did not start, by result kind only</param>
public sealed class StartMicrosoftSignInCommandHandler(
    ISourceAccountRepository repository,
    IMicrosoftTokenClient tokenClient,
    IPendingSignInStore pendingSignIns,
    IOptions<MicrosoftSignInOptions> options,
    IDistillClock clock,
    ILogger<StartMicrosoftSignInCommandHandler> logger) : IRequestHandler<StartMicrosoftSignInCommand, StartMicrosoftSignInOutcome>
{
    public async Task<StartMicrosoftSignInOutcome> Handle(StartMicrosoftSignInCommand request, CancellationToken cancellationToken)
    {
        if (request.AccountId is null && request.Input is { } named && AccountDisplayNameRule.Normalize(named.DisplayName).Length == 0)
        {
            return NotStarted(StartMicrosoftSignInResult.InvalidName);
        }

        if (!options.Value.IsConfigured)
        {
            return NotStarted(StartMicrosoftSignInResult.NotConfigured);
        }

        string displayName;
        string mailboxAddress;
        string? iconKey = null;
        if (request.AccountId is { } accountId)
        {
            var account = await repository.FindAsync(accountId, cancellationToken);
            if (account is null)
            {
                return NotStarted(StartMicrosoftSignInResult.UnknownAccount);
            }

            if (!SourceAccountKinds.IsMicrosoftMailbox(account))
            {
                return NotStarted(StartMicrosoftSignInResult.NotMicrosoftAccount);
            }

            if (request.Purpose == MicrosoftSignInPurpose.OpenLinks && account.NeedsSignIn)
            {
                return NotStarted(StartMicrosoftSignInResult.MailboxNeedsSignIn);
            }

            displayName = account.DisplayName;
            mailboxAddress = account.UserName;
        }
        else if (request.Input is { } input)
        {
            if (request.Purpose == MicrosoftSignInPurpose.OpenLinks)
            {
                throw new ArgumentException("An open-link sign-in needs an account id.", nameof(request));
            }

            displayName = AccountDisplayNameRule.Normalize(input.DisplayName);
            mailboxAddress = input.MailboxAddress.Trim();
            iconKey = input.IconKey;
            var existing = await repository.ListAsync(cancellationToken);
            if (existing.Any(stored => SourceAccountMailbox.IsMicrosoftMailbox(stored, mailboxAddress)))
            {
                return NotStarted(StartMicrosoftSignInResult.AccountAlreadyExists);
            }
        }
        else
        {
            throw new ArgumentException("A Microsoft sign-in needs either an input or an account id.", nameof(request));
        }

        if (!pendingSignIns.TryReserve(clock.UtcNow))
        {
            return NotStarted(StartMicrosoftSignInResult.TooManyPending);
        }

        var filled = false;
        try
        {
            var start = request.Purpose == MicrosoftSignInPurpose.OpenLinks
                ? await tokenClient.StartOpenLinkDeviceCodeAsync(cancellationToken)
                : await tokenClient.StartDeviceCodeAsync(cancellationToken);
            if (start.Codes is not { } codes)
            {
                return NotStarted(start.Kind == MicrosoftDeviceCodeStartKind.ClientRejected
                    ? StartMicrosoftSignInResult.ClientRejected
                    : StartMicrosoftSignInResult.MicrosoftUnavailable);
            }

            var signIn = NewSignIn(codes, displayName, mailboxAddress, request.AccountId, iconKey, request.Purpose);
            pendingSignIns.AddReserved(signIn);
            filled = true;
            return new StartMicrosoftSignInOutcome(
                StartMicrosoftSignInResult.Started,
                new MicrosoftSignInStarted(signIn.Id, codes.UserCode, codes.VerificationUri, signIn.ExpiresUtc, signIn.IntervalSeconds));
        }
        finally
        {
            if (!filled)
            {
                pendingSignIns.ReleaseReservation();
            }
        }
    }

    private PendingMicrosoftSignIn NewSignIn(
        MicrosoftDeviceCode codes, string displayName, string mailboxAddress, Guid? accountId, string? iconKey, MicrosoftSignInPurpose purpose)
    {
        var now = clock.UtcNow;
        var interval = Math.Max(MicrosoftMailboxDefaults.MinIntervalSeconds, codes.IntervalSeconds);
        return new PendingMicrosoftSignIn
        {
            Id = Guid.NewGuid(),
            DeviceCode = codes.DeviceCode,
            DisplayName = displayName,
            MailboxAddress = mailboxAddress,
            AccountId = accountId,
            IconKey = iconKey,
            Purpose = purpose,
            ExpiresUtc = now.AddSeconds(Math.Min(codes.ExpiresInSeconds, MicrosoftMailboxDefaults.MaxSignInLifetimeSeconds)),
            IntervalSeconds = interval,
            NextPollUtc = now.AddSeconds(interval),
        };
    }

    private StartMicrosoftSignInOutcome NotStarted(StartMicrosoftSignInResult result)
    {
        logger.LogWarning("Microsoft sign-in did not start: {Result}", result);
        return new StartMicrosoftSignInOutcome(result, null);
    }
}
