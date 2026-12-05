// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a passkey sign-in without a user name (internet mode, anonymous): new options with a challenge, kept for one answer.
/// </summary>
public sealed record StartPasskeySignInCommand : IRequest<PasskeyOutcome>;
