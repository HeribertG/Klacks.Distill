// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the subject phrase of a sender block rule.
/// </summary>
/// <param name="Id">The rule</param>
/// <param name="Input">The new subject phrase</param>
public sealed record UpdateSenderBlockRuleCommand(Guid Id, SenderBlockRuleSubjectInput Input) : IRequest<SenderBlockWriteResult>;
