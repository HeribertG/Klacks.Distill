// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Runs one pass on demand. The result is null when another pass is already running.
/// </summary>
public sealed record RunPipelineCommand : IRequest<PipelineRunResult?>;
