// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads whether the Microsoft sign-in is ready and which own application id the owner entered.
/// </summary>
public sealed record GetMicrosoftSignInSettingsQuery : IRequest<MicrosoftSignInSettingsSummary>;
