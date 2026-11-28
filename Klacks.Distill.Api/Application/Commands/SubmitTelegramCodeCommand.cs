// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Sends the login code of a waiting Telegram sign-in. The string form shows the sign-in id only.
/// </summary>
public sealed record SubmitTelegramCodeCommand(Guid SignInId, string Code) : IRequest<SubmitTelegramSignInOutcome>
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(SignInId)).Append(" = ").Append(SignInId);
        return true;
    }
}
