// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tests the connection of a stored account with its stored credentials and reports the kind of result, without running a pass.
/// A stored password that can no longer be decrypted is reported as a failed test, without detail.
/// </summary>
/// <param name="repository">Finds the account</param>
/// <param name="protector">Decrypts the mailbox password</param>
/// <param name="tester">Connects to the mailbox</param>
public sealed class TestSourceAccountConnectionCommandHandler(
    ISourceAccountRepository repository,
    ISecretProtector protector,
    ISourceConnectionTester tester) : IRequestHandler<TestSourceAccountConnectionCommand, SourceConnectionTestResult?>
{
    public async Task<SourceConnectionTestResult?> Handle(
        TestSourceAccountConnectionCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        string secret;
        try
        {
            secret = protector.Unprotect(account.ProtectedSecret);
        }
        catch (CryptographicException)
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }

        return await tester.TestAsync(account, MailboxCredential.Password(secret), cancellationToken);
    }
}
