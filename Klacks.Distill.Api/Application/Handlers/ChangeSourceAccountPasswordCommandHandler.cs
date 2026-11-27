// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores a new password for a password mailbox, encrypted like on create. Only the secret changes: the connection is not tested and
/// the last error stays as it is (the next pass or test overwrites it). A Microsoft account is refused, its secret is a sign-in. A pass
/// that is already running keeps the account it loaded at its start. Nothing is logged.
/// </summary>
/// <param name="repository">Reads the account and stores the new secret</param>
/// <param name="protector">Encrypts the password</param>
public sealed class ChangeSourceAccountPasswordCommandHandler(ISourceAccountRepository repository, ISecretProtector protector)
    : IRequestHandler<ChangeSourceAccountPasswordCommand, ChangeSourceAccountPasswordResult>
{
    public async Task<ChangeSourceAccountPasswordResult> Handle(
        ChangeSourceAccountPasswordCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return ChangeSourceAccountPasswordResult.UnknownAccount;
        }

        if (!SourceAccountKinds.IsPasswordMailbox(account))
        {
            return ChangeSourceAccountPasswordResult.NotPasswordAccount;
        }

        var saved = await repository.SavePasswordSecretAsync(account.Id, protector.Protect(request.Password), cancellationToken);
        return saved ? ChangeSourceAccountPasswordResult.Changed : ChangeSourceAccountPasswordResult.UnknownAccount;
    }
}
