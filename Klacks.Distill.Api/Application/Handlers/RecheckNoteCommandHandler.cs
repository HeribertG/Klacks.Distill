// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Rechecks one mail note on the owner's return to Distill (feature F36): asks its mailbox once, read-only, for the read state and the
/// answered flag of just that mail, by its stored UID validity, UID and Message-ID, exactly as a pass asks (the request is built by
/// <see cref="MailReadStatePass.RequestFor"/>, read by <see cref="ISourceReader.CheckReadStatesAsync"/> and stored by
/// <see cref="MailReadStatePass.RecordAsync"/>), and answers the note as the list shows it. A reference without a note, an expired
/// note while the purge is on, or a note whose account is gone is not found; a note of a chat or linked-device account is no mail
/// note. A note the pass would not ask about either is answered as it is, without the gate and without a login: done by the owner,
/// already deleted (found in the trash by its Message-ID, which a later check could not confirm again),
/// an account switched off, needing a new sign-in, with both step-back switches off, without a UID validity, or a mail stored under
/// another UID validity. Otherwise the gate (<see cref="INoteRecheckGate"/>) must let it through before any login. A mailbox that
/// cannot be reached or answers too slowly (<see cref="NoteRecheckDefaults.MailboxTimeoutSeconds"/>), a refused login (which also
/// holds the account in the gate) or a credential that cannot be produced change no note (the next pass will) and never write the
/// account's last error, sync state or position; the stored note is answered then. Like a pass, the credential resolver may still
/// store a rotated Microsoft refresh token or mark the account as needing a new sign-in when Microsoft refuses the refresh. A folder
/// that now reports another UID validity than the account stored is not recorded (the pass handles that change). A note of a Telegram
/// or Slack account (feature F37) is rechecked the same way through <see cref="IChatReadStateReader"/> (read state and answered flag of
/// just that message, as a pass asks them, stored by <see cref="ChatReadStatePass.RecordAsync"/>), behind the same gate and the same
/// rules: done, an account switched off or needing a new sign-in, or both switches off answer the stored note without a call; a source
/// that refuses the token holds the account in the gate and writes nothing (the next pass marks it); a source that cannot be reached or
/// answers too slowly (<see cref="ChatReadStateDefaults.RecheckTimeoutSeconds"/>) changes nothing. A note of any other chat or linked
/// device account is no note that can be rechecked (<see cref="RecheckNoteOutcome.NotMailNote"/>). Logs carry the
/// reference id, the account id and the exception type only.
/// </summary>
/// <param name="readStates">Reads the note as a check candidate and stores what the mailbox says</param>
/// <param name="accounts">Reads the account of the note</param>
/// <param name="messages">Reads the note as the list shows it and its link source</param>
/// <param name="reader">Asks the mailbox</param>
/// <param name="chatReader">Asks a Telegram or Slack account</param>
/// <param name="credentials">Produces the login credential</param>
/// <param name="gate">Limits rechecks per note and in all</param>
/// <param name="links">Builds the open link of the note</param>
/// <param name="clock">UTC now</param>
/// <param name="options">The purge switch</param>
/// <param name="logger">Logs by id and exception type</param>
public sealed class RecheckNoteCommandHandler(
    IMailReadStateRepository readStates,
    ISourceAccountRepository accounts,
    IMessageRepository messages,
    ISourceReader reader,
    IChatReadStateReader chatReader,
    IMailboxCredentialResolver credentials,
    INoteRecheckGate gate,
    NoteLinkResolver links,
    IDistillClock clock,
    IOptions<DistillOptions> options,
    ILogger<RecheckNoteCommandHandler> logger) : IRequestHandler<RecheckNoteCommand, RecheckNoteOutcome>
{
    public async Task<RecheckNoteOutcome> Handle(RecheckNoteCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        DateTime? hideExpiredAtUtc = options.Value.NotePurgeEnabled ? now : null;
        var target = await readStates.FindRecheckTargetAsync(request.MessageRefId, hideExpiredAtUtc, cancellationToken);
        if (target is null)
        {
            return RecheckNoteOutcome.NotFound();
        }

        var account = await accounts.FindAsync(target.AccountId, cancellationToken);
        if (account is null)
        {
            return RecheckNoteOutcome.NotFound();
        }

        if (ChatReadStateKinds.Supports(account))
        {
            return await RecheckChatAsync(request.MessageRefId, account, hideExpiredAtUtc, now, cancellationToken);
        }

        if (!SourceAccountKinds.IsMailbox(account))
        {
            return RecheckNoteOutcome.NotMailNote();
        }

        var readState = RequestOf(account, target);
        if (readState is not null)
        {
            if (!gate.TryEnter(account.Id, request.MessageRefId, now, out var retryAfterSeconds))
            {
                return RecheckNoteOutcome.RateLimited(retryAfterSeconds);
            }

            await AskMailboxAsync(request.MessageRefId, account, readState, cancellationToken);
        }

        return await AnswerAsync(request.MessageRefId, hideExpiredAtUtc, cancellationToken);
    }

    private static MailReadStateRequest? RequestOf(SourceAccount account, MailRecheckTarget target)
    {
        if (target.IsDone
            || target.Candidate.SourceReadState == SourceReadState.Deleted
            || !account.IsEnabled || account.NeedsSignIn || !MailReadStatePass.AsksReadState(account)
            || account.UidValidity is not { } uidValidity)
        {
            return null;
        }

        var readState = MailReadStatePass.RequestFor(uidValidity, [target.Candidate]);
        return readState.CheckUids.Count == 0 ? null : readState;
    }

    private async Task AskMailboxAsync(
        Guid messageRefId, SourceAccount account, MailReadStateRequest readState, CancellationToken cancellationToken)
    {
        SourceFetchResult? fetch;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(NoteRecheckDefaults.MailboxTimeoutSeconds));
        try
        {
            fetch = await new MailboxCredentialRead(accounts, credentials, clock, logger).ReadAsync(
                account,
                (credential, _) => reader.CheckReadStatesAsync(account, credential, readState, timeout.Token),
                recordCredentialFailure: false,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            if (exception is MailboxLoginRejectedException)
            {
                gate.HoldAccount(account.Id, clock.UtcNow);
            }

            logger.LogWarning(
                "The note of message reference {MessageRefId} could not be rechecked in source account {AccountId}: {ErrorType}",
                messageRefId, account.Id, exception.GetType().Name);
            return;
        }

        if (fetch is not null && fetch.UidValidity == account.UidValidity)
        {
            await new MailReadStatePass(readStates, clock, logger).RecordAsync(account, fetch, cancellationToken);
        }
    }

    private async Task<RecheckNoteOutcome> RecheckChatAsync(
        Guid messageRefId, SourceAccount account, DateTime? hideExpiredAtUtc, DateTime now, CancellationToken cancellationToken)
    {
        var target = await readStates.FindChatRecheckTargetAsync(messageRefId, hideExpiredAtUtc, cancellationToken);
        if (target is null)
        {
            return RecheckNoteOutcome.NotFound();
        }

        if (!target.IsDone && account.IsEnabled && !account.NeedsSignIn && ChatReadStatePass.AsksReadState(account))
        {
            if (!gate.TryEnter(account.Id, messageRefId, now, out var retryAfterSeconds))
            {
                return RecheckNoteOutcome.RateLimited(retryAfterSeconds);
            }

            await AskChatSourceAsync(messageRefId, account, target.Candidate, cancellationToken);
        }

        return await AnswerAsync(messageRefId, hideExpiredAtUtc, cancellationToken);
    }

    private async Task AskChatSourceAsync(
        Guid messageRefId, SourceAccount account, ChatReadStateCandidate candidate, CancellationToken cancellationToken)
    {
        ChatReadStateCheck check;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(ChatReadStateDefaults.RecheckTimeoutSeconds));
        try
        {
            var resolution = await credentials.ResolveAsync(account, cancellationToken);
            if (resolution.Credential is not { } credential)
            {
                return;
            }

            check = await chatReader.CheckReadStatesAsync(account, credential, [candidate], timeout.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The note of message reference {MessageRefId} could not be rechecked in source account {AccountId}: {ErrorType}",
                messageRefId, account.Id, exception.GetType().Name);
            return;
        }

        if (check.SignInRequired)
        {
            gate.HoldAccount(account.Id, clock.UtcNow);
            return;
        }

        await new ChatReadStatePass(readStates, clock, logger).RecordAsync(account.Id, check, cancellationToken);
    }

    private async Task<RecheckNoteOutcome> AnswerAsync(Guid messageRefId, DateTime? hideExpiredAtUtc, CancellationToken cancellationToken)
    {
        var note = await messages.FindNoteAsync(messageRefId, cancellationToken, hideExpiredAtUtc);
        if (note is null)
        {
            return RecheckNoteOutcome.NotFound();
        }

        var sources = await messages.ListLinkSourcesAsync([messageRefId], cancellationToken);
        return RecheckNoteOutcome.Rechecked(NoteListItemLinks.Apply(note, sources.GetValueOrDefault(messageRefId), links));
    }
}
