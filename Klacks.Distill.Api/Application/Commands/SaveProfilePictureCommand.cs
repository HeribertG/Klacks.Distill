// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the owner's profile picture; the answer is false (and nothing is stored) when the bytes are no acceptable JPEG.
/// </summary>
/// <param name="Content">The uploaded bytes, at most <see cref="Constants.ProfilePictureRules.MaxBytes"/> long</param>
public sealed record SaveProfilePictureCommand(byte[] Content) : IRequest<bool>;
