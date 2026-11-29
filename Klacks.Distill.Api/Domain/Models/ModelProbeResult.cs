// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The result of one test call of a model.
/// </summary>
/// <param name="Passed">True when the model answered</param>
/// <param name="ErrorKind">Fixed category of the failure; null when it passed. Never text from the provider.</param>
/// <param name="DurationMs">Duration of the call</param>
/// <param name="InputTokens">Input tokens the provider reported (cache tokens included)</param>
/// <param name="OutputTokens">Output tokens the provider reported</param>
public sealed record ModelProbeResult(bool Passed, ModelTestErrorKind? ErrorKind, int DurationMs, int InputTokens, int OutputTokens);
