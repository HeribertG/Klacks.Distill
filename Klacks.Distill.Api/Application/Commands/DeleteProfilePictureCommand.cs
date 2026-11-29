// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes the owner's profile picture; nothing happens when none is stored.
/// </summary>
public sealed record DeleteProfilePictureCommand : IRequest;
