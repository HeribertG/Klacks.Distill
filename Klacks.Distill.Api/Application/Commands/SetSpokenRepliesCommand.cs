// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Switches spoken replies on or off and returns the effective switch before the change; engine, address, key and voice stay.
/// </summary>
/// <param name="SpokenReplies">True reads answers aloud</param>
public sealed record SetSpokenRepliesCommand(bool SpokenReplies) : IRequest<bool>;
