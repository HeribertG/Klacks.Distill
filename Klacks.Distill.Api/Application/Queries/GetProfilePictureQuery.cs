// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the stored JPEG bytes of the owner's profile picture; the answer is null when none is stored.
/// </summary>
public sealed record GetProfilePictureQuery : IRequest<byte[]?>;
