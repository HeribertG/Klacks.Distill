// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes the owner's own Microsoft application id, so the configured id applies again at once.
/// </summary>
public sealed record ResetMicrosoftSignInClientIdCommand : IRequest<bool>;
