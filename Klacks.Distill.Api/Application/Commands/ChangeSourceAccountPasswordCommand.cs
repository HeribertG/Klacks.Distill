// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the stored password of a password mailbox. The password is a secret: it is never logged or returned, and the string form
/// of the command shows the account id only.
/// </summary>
/// <param name="AccountId">Id of the password account</param>
/// <param name="Password">The new password, exactly as typed</param>
public sealed record ChangeSourceAccountPasswordCommand(Guid AccountId, string Password) : IRequest<ChangeSourceAccountPasswordResult>
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(Assignment).Append(AccountId);
        return true;
    }
}
