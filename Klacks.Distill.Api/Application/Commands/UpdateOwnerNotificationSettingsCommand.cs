// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the owner's notification settings, the bot token included.
/// </summary>
/// <param name="Input">The validated settings; its string form shows no token</param>
public sealed record UpdateOwnerNotificationSettingsCommand(OwnerNotificationSettingsInput Input) : IRequest<UpdateOwnerNotificationSettingsResult>;
