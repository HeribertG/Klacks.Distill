// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of an answer that says why speech input produced no text. Nothing of the speech service's own answer is part of it.
/// </summary>
/// <param name="Kind">The kind of failure</param>
public sealed record SpeechFailure(SpeechFailureKind Kind);
