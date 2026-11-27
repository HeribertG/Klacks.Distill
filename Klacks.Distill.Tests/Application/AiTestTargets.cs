// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

internal static class AiTestTargets
{
    internal static SourceAccount MailAccount() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, ProcessingMode = SourceProcessingMode.Distill,
    };

    internal static SourceAccount SlackAccount(SourceProcessingMode mode) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, ProcessingMode = mode,
    };

    internal static MessageRef RefOf(SourceAccount account, bool excludedFromAi = false) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = account.Id, ExcludedFromAi = excludedFromAi,
    };
}
