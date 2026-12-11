// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The notices of what a sign-in cancelled on the recovery way (<c>sign_in_cancel_notice</c>, F47), per session.
/// </summary>
public interface ISignInCancelNoticeRepository
{
    /// <summary>The notices of one session, the oldest announcement first.</summary>
    /// <param name="sessionId">The session whose sign-in cancelled</param>
    Task<IReadOnlyList<SignInCancelNotice>> ListAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Deletes the notices of one session (the owner confirmed them); how many were deleted.</summary>
    /// <param name="sessionId">The session that confirms</param>
    Task<int> AcknowledgeAsync(Guid sessionId, CancellationToken cancellationToken);
}
