// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a Microsoft device code sign-in, either for a new account (<paramref name="Input"/> set), to renew the sign-in of an existing
/// Microsoft account (<paramref name="AccountId"/> set), or to set up the open links of an existing Microsoft account
/// (<paramref name="AccountId"/> set and <paramref name="Purpose"/> = <see cref="MicrosoftSignInPurpose.OpenLinks"/>). Exactly one of
/// the first two is set.
/// </summary>
public sealed record StartMicrosoftSignInCommand(
    MicrosoftSignInInput? Input, Guid? AccountId, MicrosoftSignInPurpose Purpose = MicrosoftSignInPurpose.Mailbox)
    : IRequest<StartMicrosoftSignInOutcome>;
