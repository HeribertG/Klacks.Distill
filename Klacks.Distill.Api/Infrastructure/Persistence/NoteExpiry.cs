// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The one meaning of "this note's 90 days are over": <c>expires_utc</c> at or before the given time. The purge deletes by
/// <see cref="ExpiredAt"/>; the note list, its counts and "mark all shown done" hide by its exact complement <see cref="NotExpiredAt"/>
/// on the note join, and the
/// open link of a note leaves out the references whose note it selects.
/// </summary>
public static class NoteExpiry
{
    /// <param name="nowUtc">The instant at which a note counts as expired</param>
    public static Expression<Func<MessageNote, bool>> ExpiredAt(DateTime nowUtc) => note => note.ExpiresUtc <= nowUtc;

    /// <param name="nowUtc">The instant at which a note counts as expired</param>
    public static Expression<Func<MessageNote, bool>> NotExpiredAt(DateTime nowUtc)
    {
        var expired = ExpiredAt(nowUtc);
        return Expression.Lambda<Func<MessageNote, bool>>(Expression.Not(expired.Body), expired.Parameters);
    }
}
