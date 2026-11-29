// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The retention floor (<c>Domain.Services.RetentionFloor.IsTooOld</c>) as one database predicate on a chat reference: its message
/// was received at or before the floor. The purge lists a note-less chat reference by <see cref="TooOldAt"/>; the chat re-read lists
/// pending chat references by its exact complement <see cref="NotTooOldAt"/>, so a pending chat reference is always in exactly one of
/// the two lists.
/// </summary>
public static class ChatReferenceRetention
{
    /// <param name="floorUtc">The retention floor of this run</param>
    public static Expression<Func<MessageRef, bool>> TooOldAt(DateTime floorUtc) => message => message.ReceivedUtc <= floorUtc;

    /// <param name="floorUtc">The retention floor of this run</param>
    public static Expression<Func<MessageRef, bool>> NotTooOldAt(DateTime floorUtc)
    {
        var tooOld = TooOldAt(floorUtc);
        return Expression.Lambda<Func<MessageRef, bool>>(Expression.Not(tooOld.Body), tooOld.Parameters);
    }
}
