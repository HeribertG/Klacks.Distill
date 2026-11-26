// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// The database refused to store a message reference or a note. The cause is kept as the inner exception only;
/// the message never carries data from the mail.
/// </summary>
/// <param name="cause">The database error</param>
public sealed class MessageStorageException(Exception cause) : Exception("A message reference or note could not be stored", cause);
