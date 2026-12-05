// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes the paired chat and keeps the bot token.
/// </summary>
/// <param name="Device">The device and address of the request, for the sign-in log and the alert to the old recipient</param>
public sealed record RemoveBotRecipientCommand(SignInDevice Device) : IRequest;
