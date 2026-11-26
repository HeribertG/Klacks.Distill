// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Deletes a stored LLM model; the default model is refused.
/// </summary>
/// <param name="ModelId">Model id of the stored model</param>
public sealed record DeleteLlmModelCommand(string ModelId) : IRequest<DeleteLlmModelResult>;
