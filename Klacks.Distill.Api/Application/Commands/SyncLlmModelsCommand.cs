// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Runs the model update; the answer is null when another update is running.
/// </summary>
/// <param name="ProviderId">Only this provider is updated (it must be enabled); null updates every enabled provider</param>
public sealed record SyncLlmModelsCommand(string? ProviderId = null) : IRequest<LlmModelSyncResult?>;
