// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The answer of the navigation skill to the model: which add dialog Distill opens, and the fixed reminder that the owner types his
/// data there himself.
/// </summary>
/// <param name="Kind">The kind whose add dialog opens</param>
/// <param name="Note">A fixed English sentence written by Distill</param>
public sealed record AssistantNavigationResult(SourceKind Kind, string Note);
