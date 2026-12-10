// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes server, port, encryption and user name of a password mailbox, so a wrong server no longer means delete and add again. The
/// new settings are tested first, with the new password when one is given and with the stored one otherwise; the stored password is
/// only ever sent to the stored server, so a changed server needs the password typed again (a session thief cannot point the stored
/// password at a server of their own). Only a connected test stores them, together with the new password, and clears the last error;
/// without a new password the write happens only while the stored password is still the tested one. A failed test stores nothing. The test is guarded by the sign-in halt of the new mailbox like any test
/// (<see cref="SignInHaltLedger"/>). Refused before anything is tried: an unknown account, an account that is not a password mailbox,
/// a Microsoft mail server (Distill never sends a password there) and a mailbox another account already reads; that last check runs
/// again under the mailbox creation lock right before the write, the test itself runs outside the lock. A changed server or user name
/// clears the mailbox position, so the other mailbox starts fresh; a changed port or encryption keeps it. Nothing is logged here.
/// </summary>
/// <param name="repository">Reads the accounts and stores the new settings</param>
/// <param name="protector">Encrypts a new password</param>
/// <param name="credentials">Decrypts the stored password when no new one is given</param>
/// <param name="tester">Connects to the mailbox with the new settings</param>
/// <param name="halts">Counts the rejected passwords per mailbox and holds the sign-in halt</param>
/// <param name="creationLock">Serialises the duplicate check and the write</param>
public sealed class ChangeMailboxConnectionCommandHandler(
    ISourceAccountRepository repository,
    ISecretProtector protector,
    IMailboxCredentialResolver credentials,
    ISourceConnectionTester tester,
    SignInHaltLedger halts,
    IMailboxCreationLock creationLock) : IRequestHandler<ChangeMailboxConnectionCommand, ChangeMailboxConnectionOutcome>
{
    public async Task<ChangeMailboxConnectionOutcome> Handle(ChangeMailboxConnectionCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        var stored = await repository.FindAsync(request.AccountId, cancellationToken);
        if (stored is null)
        {
            return Refused(ChangeMailboxConnectionResult.UnknownAccount);
        }

        if (!SourceAccountKinds.IsPasswordMailbox(stored))
        {
            return Refused(ChangeMailboxConnectionResult.NotPasswordAccount);
        }

        if (MicrosoftMailHostRule.IsMicrosoftHost(input.Host))
        {
            return Refused(ChangeMailboxConnectionResult.MicrosoftHost);
        }

        if (!SourceAccountMailbox.IsSameHost(stored.Host, input.Host) && !HasNewPassword(input.Password))
        {
            return Refused(ChangeMailboxConnectionResult.PasswordRequired);
        }

        if (await IsReadByAnotherAccountAsync(stored.Id, input, cancellationToken))
        {
            return Refused(ChangeMailboxConnectionResult.AlreadyExists);
        }

        var candidate = Candidate(stored, input);
        var haltKey = SignInHaltLedger.KeyOf(candidate.UserName, candidate.Host);
        if (!halts.MayTry(haltKey))
        {
            return Tested(false, SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInHalted));
        }

        var test = halts.Count(haltKey, await TestAsync(candidate, input.Password, cancellationToken));
        if (test.Kind != SourceConnectionTestKind.Connected)
        {
            return Tested(false, test);
        }

        using (await creationLock.AcquireAsync(cancellationToken))
        {
            if (await IsReadByAnotherAccountAsync(stored.Id, input, cancellationToken))
            {
                return Refused(ChangeMailboxConnectionResult.AlreadyExists);
            }

            var newPassword = HasNewPassword(input.Password);
            var update = new MailboxConnectionUpdate(
                stored.Id, input.Host, input.Port, input.UseSsl, input.UserName,
                newPassword ? protector.Protect(input.Password!) : null,
                newPassword ? null : stored.ProtectedSecret,
                !SourceAccountMailbox.IsMailbox(stored, input.Host, input.UserName));
            return Tested(await repository.SaveMailboxConnectionAsync(update, cancellationToken), test);
        }
    }

    private async Task<bool> IsReadByAnotherAccountAsync(Guid accountId, MailboxConnectionInput input, CancellationToken cancellationToken) =>
        (await repository.ListAsync(cancellationToken))
            .Any(other => other.Id != accountId && SourceAccountMailbox.IsMailbox(other, input.Host, input.UserName));

    private async Task<SourceConnectionTestResult> TestAsync(SourceAccount candidate, string? newPassword, CancellationToken cancellationToken)
    {
        if (HasNewPassword(newPassword))
        {
            return await tester.TestAsync(candidate, MailboxCredential.Password(newPassword!), cancellationToken);
        }

        var resolution = await credentials.ResolveAsync(candidate, cancellationToken);
        return resolution.Credential is { } credential
            ? await tester.TestAsync(candidate, credential, cancellationToken)
            : SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
    }

    private static SourceAccount Candidate(SourceAccount stored, MailboxConnectionInput input) => new()
    {
        Id = stored.Id,
        Kind = stored.Kind,
        AuthKind = stored.AuthKind,
        DisplayName = stored.DisplayName,
        Host = input.Host,
        Port = input.Port,
        UseSsl = input.UseSsl,
        UserName = input.UserName,
        ProtectedSecret = stored.ProtectedSecret,
        Folder = stored.Folder,
        IsEnabled = stored.IsEnabled,
        CreatedUtc = stored.CreatedUtc,
    };

    private static bool HasNewPassword(string? password) => !string.IsNullOrWhiteSpace(password);

    private static ChangeMailboxConnectionOutcome Refused(ChangeMailboxConnectionResult result) => new(result, null);

    private static ChangeMailboxConnectionOutcome Tested(bool saved, SourceConnectionTestResult test) =>
        new(ChangeMailboxConnectionResult.Tested, new MailboxConnectionChange(saved, test));
}
