// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a Microsoft device code sign-in, either for a new account (<paramref name="Input"/> set) or to renew the sign-in of an
/// existing Microsoft account (<paramref name="AccountId"/> set). Exactly one of the two is set.
/// </summary>
public sealed record StartMicrosoftSignInCommand(MicrosoftSignInInput? Input, Guid? AccountId) : IRequest<StartMicrosoftSignInOutcome>;
