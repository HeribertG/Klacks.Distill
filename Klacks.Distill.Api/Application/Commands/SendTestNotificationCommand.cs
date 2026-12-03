// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Sends the owner the fixed test message.
/// </summary>
public sealed record SendTestNotificationCommand : IRequest<SendTestNotificationResult>;
