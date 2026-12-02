// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the audit of the assistant's actions within the retention time, newest first.
/// </summary>
public sealed record ListAssistantActionsQuery : IRequest<IReadOnlyList<AssistantActionLogItem>>;
