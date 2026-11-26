// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the effective note language and daily token budget together with today's token use.
/// </summary>
public sealed record GetDistillSettingsQuery : IRequest<DistillSettingsSummary>;
