// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes one entry of the owner's name list; the answer is false when there is no such entry.
/// </summary>
/// <param name="Id">The id of the entry</param>
public sealed record DeleteSpeechGlossaryEntryCommand(Guid Id) : IRequest<bool>;
