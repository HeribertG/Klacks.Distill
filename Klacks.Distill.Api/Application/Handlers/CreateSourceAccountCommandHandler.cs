// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores a new IMAP source account. The password is encrypted before it reaches the repository.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="protector">Encrypts the mailbox password</param>
/// <param name="clock">Creation time</param>
public sealed class CreateSourceAccountCommandHandler(
    ISourceAccountRepository repository,
    ISecretProtector protector,
    IDistillClock clock) : IRequestHandler<CreateSourceAccountCommand, Guid>
{
    private const string InboxFolder = "INBOX";

    public async Task<Guid> Handle(CreateSourceAccountCommand request, CancellationToken cancellationToken)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Imap,
            AuthKind = SourceAuthKind.Password,
            DisplayName = request.Input.DisplayName,
            Host = request.Input.Host,
            Port = request.Input.Port,
            UseSsl = request.Input.UseSsl,
            UserName = request.Input.UserName,
            ProtectedSecret = protector.Protect(request.Input.Password),
            Folder = InboxFolder,
            IsEnabled = true,
            CreatedUtc = clock.UtcNow,
        };

        await repository.AddAsync(account, cancellationToken);
        return account.Id;
    }
}
