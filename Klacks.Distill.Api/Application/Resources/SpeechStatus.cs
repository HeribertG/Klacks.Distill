// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Whether speech input can be used now.
/// </summary>
/// <param name="Engine">The stored engine</param>
/// <param name="Ready">True when the engine is set up and its service answered the health check</param>
/// <param name="Reason">Why it is not ready: <c>NotConfigured</c>, <c>Unreachable</c> or <c>Refused</c>; null when ready</param>
public sealed record SpeechStatus(SpeechEngine Engine, bool Ready, SpeechFailureKind? Reason);
