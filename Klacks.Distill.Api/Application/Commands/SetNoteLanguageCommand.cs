// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the language of new notes only and returns the effective language before the change; it applies from the next pass.
/// </summary>
/// <param name="NoteLanguage">A checked short language code</param>
public sealed record SetNoteLanguageCommand(string NoteLanguage) : IRequest<string>;
