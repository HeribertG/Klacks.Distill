// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the subject phrase of a sender block rule (blank removes it); refused for an unknown rule and when another rule would then
/// say the same.
/// </summary>
/// <param name="rules">Stores the rules</param>
public sealed class UpdateSenderBlockRuleCommandHandler(ISenderBlockRuleRepository rules)
    : IRequestHandler<UpdateSenderBlockRuleCommand, SenderBlockWriteResult>
{
    public async Task<SenderBlockWriteResult> Handle(UpdateSenderBlockRuleCommand request, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.FirstOrDefault(rule => rule.Id == request.Id) is not { } stored)
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
        }

        var phrase = SenderBlockInputRule.SubjectPhraseOf(request.Input.SubjectPhrase);
        if (SenderBlockInputRule.IsTaken(existing, stored.Scope, stored.Sender, phrase, stored.Id))
        {
            return new SenderBlockWriteResult(SenderBlockWriteOutcome.AlreadyExists);
        }

        return await rules.UpdateSubjectPhraseAsync(stored.Id, phrase, cancellationToken)
            ? new SenderBlockWriteResult(SenderBlockWriteOutcome.Saved)
            : new SenderBlockWriteResult(SenderBlockWriteOutcome.NotFound);
    }
}
