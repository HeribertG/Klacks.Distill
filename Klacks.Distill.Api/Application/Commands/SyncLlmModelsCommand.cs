// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Runs the model update; the answer is null when another update is running.
/// </summary>
public sealed record SyncLlmModelsCommand : IRequest<LlmModelSyncResult?>;
