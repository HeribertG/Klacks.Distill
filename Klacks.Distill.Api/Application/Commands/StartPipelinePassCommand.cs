// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts one pass in the background. The result says whether it was started or a pass is already running.
/// </summary>
public sealed record StartPipelinePassCommand : IRequest<StartPipelinePassResult>;
