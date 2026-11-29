// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Switches a stored LLM model on or off by the owner's hand; switching the default model off is refused.
/// </summary>
/// <param name="ModelId">Model id of the stored model</param>
/// <param name="IsEnabled">Whether the model may be used</param>
public sealed record SetLlmModelEnabledCommand(string ModelId, bool IsEnabled) : IRequest<SetLlmModelEnabledResult>;
