// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface ISourceReader
{
    Task<SourceFetchResult> FetchNewAsync(SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken);
}
