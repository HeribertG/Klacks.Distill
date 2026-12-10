// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Adds an entry to the owner's name list.
/// </summary>
/// <param name="Input">The term and its mishearings</param>
public sealed record AddSpeechGlossaryEntryCommand(SpeechGlossaryEntryInput Input) : IRequest<SpeechGlossaryWriteResult>;
