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
/// <param name="Undo">Only for clearing "done": true is the undo of a "done" just set and clears only "done", so the note gets back its
/// exact earlier state; false (the default) is an explicit reopen, which also keeps a note read, moved or deleted in its source open</param>
public sealed record SetNoteFactCommand(Guid MessageRefId, NoteFact Fact, bool Set, bool Undo = false) : IRequest<NoteFactResult>;
