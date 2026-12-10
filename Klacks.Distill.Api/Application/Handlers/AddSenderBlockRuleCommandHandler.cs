// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Adds a sender block rule made from a mail note. The sender comes from the note's stored reference, never from the client. Refused:
/// a full list (<see cref="SenderBlockLimits.MaxRules"/>), an unknown note, a note that is not from a mailbox, a note whose sender was
/// judged forged (a rule would hide the genuine sender's mail), the whole domain of a recognised service, judged by the domain whatever
/// the verdict (it would hide the service's
/// genuine security notices too; one address of it may be hidden), an address without a domain, and a rule that already says the same.
/// The time is the UTC system time.
/// </summary>
/// <param name="rules">Stores the rules</param>
/// <param name="messages">Reads the note the rule is made from</param>
/// <param name="time">Names the time of the change</param>
public sealed class AddSenderBlockRuleCommandHandler(ISenderBlockRuleRepository rules, IMessageRepository messages, TimeProvider time)
    : IRequestHandler<AddSenderBlockRuleCommand, SenderBlockWriteResult>
{
    public async Task<SenderBlockWriteResult> Handle(AddSenderBlockRuleCommand request, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.Count >= SenderBlockLimits.MaxRules)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.LimitReached);
        }

        if (request.Input.MessageRefId is not { } messageRefId
            || await messages.FindNoteAsync(messageRefId, cancellationToken) is not { } note)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
        }

        if (!note.FromMailbox)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotAMailNote);
        }

        if (note.ServiceAuthenticity == ServiceAuthenticity.Failed)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.ForgedSender);
        }

        if (request.Input.WholeDomain && (note.ServiceKey is not null || note.KnownServiceDomain))
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.DomainOfKnownService);
        }

        var scope = request.Input.WholeDomain ? SenderBlockScope.Domain : SenderBlockScope.Address;
        if (SenderBlockInputRule.SenderOf(note.SenderAddress, request.Input.WholeDomain) is not { } sender)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.SenderNotValid);
        }

        var phrase = SenderBlockInputRule.SubjectPhraseOf(request.Input.SubjectPhrase);
        if (SenderBlockInputRule.IsTaken(existing, scope, sender, phrase))
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.AlreadyExists);
        }

        var rule = new SenderBlockRule
        {
            Id = Guid.NewGuid(),
            Channel = SenderBlockChannel.Mail,
            Scope = scope,
            Sender = sender,
            SubjectPhrase = phrase,
            CreatedUtc = time.GetUtcNow().UtcDateTime,
        };
        await rules.AddAsync(rule, cancellationToken);
        return new SenderBlockWriteResult(SenderBlockWriteOutcome.Saved, SenderBlockInputRule.SummaryOf(rule));
    }
}
