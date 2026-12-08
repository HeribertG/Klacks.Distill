// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One stored mail note whose read state a pass checks.
/// </summary>
/// <param name="ExternalId">The external id of its message reference (UID validity and UID)</param>
/// <param name="SourceReadState">The read state stored on the note so far</param>
/// <param name="InternetMessageId">The stored Message-ID of the mail, or null; used only to look the mail up in the trash</param>
public sealed record MailReadStateCandidate(string ExternalId, SourceReadState SourceReadState, string? InternetMessageId);
