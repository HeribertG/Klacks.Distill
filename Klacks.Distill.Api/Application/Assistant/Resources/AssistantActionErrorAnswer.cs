// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The body of a refused action route: the code and nothing else.
/// </summary>
/// <param name="Code">Why the route refused</param>
public sealed record AssistantActionErrorAnswer(AssistantActionErrorCode Code);
