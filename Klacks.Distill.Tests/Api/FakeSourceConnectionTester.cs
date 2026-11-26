// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Api;

internal sealed class FakeSourceConnectionTester : ISourceConnectionTester
{
    internal SourceConnectionTestResult Result { get; set; } = SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);

    internal List<Guid> TestedAccountIds { get; } = [];

    internal List<MailboxCredential> ReceivedCredentials { get; } = [];

    internal List<string> ReceivedHosts { get; } = [];

    internal void Forget()
    {
        TestedAccountIds.Clear();
        ReceivedCredentials.Clear();
        ReceivedHosts.Clear();
    }

    public Task<SourceConnectionTestResult> TestAsync(SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        TestedAccountIds.Add(account.Id);
        ReceivedCredentials.Add(credential);
        ReceivedHosts.Add(account.Host);
        return Task.FromResult(Result);
    }
}
