// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the assistant's running thread within the retention time, oldest message first.
/// </summary>
public sealed record ListAssistantHistoryQuery : IRequest<IReadOnlyList<AssistantHistoryItem>>;
