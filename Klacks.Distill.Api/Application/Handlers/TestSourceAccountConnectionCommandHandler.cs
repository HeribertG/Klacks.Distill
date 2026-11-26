// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tests the connection of a stored account with its stored credentials and reports the kind of result, without running a pass.
/// A stored password that can no longer be decrypted is reported as a failed test, without detail. A Microsoft account that needs a
/// new sign-in, a Microsoft sign-in that is not configured and an unreachable Microsoft sign-in service each get their own kind; then
/// no mailbox is contacted. When the mail server refuses an access token, the token is dropped and the test runs exactly once more
/// with a new one.
/// </summary>
/// <param name="repository">Finds the account</param>
/// <param name="credentials">Produces the login credential (password or access token)</param>
/// <param name="tester">Connects to the mailbox</param>
public sealed class TestSourceAccountConnectionCommandHandler(
    ISourceAccountRepository repository,
    IMailboxCredentialResolver credentials,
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

        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var result = await tester.TestAsync(account, credential, cancellationToken);
        if (!IsRejectedAccessToken(result, credential))
        {
            return result;
        }

        credentials.DiscardRejectedAccessToken(account.Id);
        var renewed = await credentials.ResolveAsync(account, cancellationToken);
        if (renewed.Credential is not { } renewedCredential)
        {
            return Unresolved(renewed);
        }

        result = await tester.TestAsync(account, renewedCredential, cancellationToken);
        if (IsRejectedAccessToken(result, renewedCredential))
        {
            credentials.DiscardRejectedAccessToken(account.Id);
        }

        return result;
    }

    private static bool IsRejectedAccessToken(SourceConnectionTestResult result, MailboxCredential credential) =>
        credential.IsAccessToken && result.Kind == SourceConnectionTestKind.AuthenticationFailed;

    private static SourceConnectionTestResult Unresolved(MailboxCredentialResolution resolution) =>
        SourceConnectionTestResult.Failure(resolution.Status switch
        {
            MailboxCredentialStatus.SignInRequired => SourceConnectionTestKind.SignInRequired,
            MailboxCredentialStatus.SignInNotConfigured => SourceConnectionTestKind.SignInNotConfigured,
            MailboxCredentialStatus.SignInServiceUnreachable => SourceConnectionTestKind.SignInServiceUnreachable,
            _ => SourceConnectionTestKind.Failed,
        });
}
