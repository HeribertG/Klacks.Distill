// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads the name list of the speech input: the built-in names and the owner's entries.
/// </summary>
public sealed record GetSpeechGlossaryQuery : IRequest<SpeechGlossarySummary>;
