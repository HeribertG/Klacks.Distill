// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the term and the mishearings of one entry of the owner's name list.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Input">The new term and mishearings</param>
public sealed record UpdateSpeechGlossaryEntryCommand(Guid Id, SpeechGlossaryEntryInput Input) : IRequest<SpeechGlossaryWriteResult>;
