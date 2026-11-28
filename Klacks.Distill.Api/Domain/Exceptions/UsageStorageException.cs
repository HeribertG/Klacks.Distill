// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// The database refused to store the token usage of a day. The usage repository raises it around the database's own exception, so the
/// application layer can tell a refused usage write from a refused message write without knowing the database library. It is a type of
/// its own rather than <see cref="MessageStorageException"/>, whose name and message say that a message reference or note could not be
/// stored, which would be false here, and because the pass handles the two differently. The cause is kept as the inner exception only;
/// the message never carries data from a message.
/// </summary>
/// <param name="cause">The database error</param>
public sealed class UsageStorageException(Exception cause) : Exception("The token usage of a day could not be stored", cause);
