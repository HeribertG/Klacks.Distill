// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Sets or clears the owner's fact "done" or "kept open" on the note of a message reference.
/// </summary>
/// <param name="MessageRefId">The message reference whose note is meant</param>
/// <param name="Fact">Done or kept open</param>
/// <param name="Set">True sets the fact (idempotent, the first time stays), false clears it</param>
public sealed record SetNoteFactCommand(Guid MessageRefId, NoteFact Fact, bool Set) : IRequest<NoteFactResult>;
