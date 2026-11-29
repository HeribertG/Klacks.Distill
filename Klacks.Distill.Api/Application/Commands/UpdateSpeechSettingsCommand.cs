// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the speech settings.
/// </summary>
/// <param name="Input">Validated engine, address and key</param>
public sealed record UpdateSpeechSettingsCommand(SpeechSettingsInput Input) : IRequest<UpdateSpeechSettingsResult>;
