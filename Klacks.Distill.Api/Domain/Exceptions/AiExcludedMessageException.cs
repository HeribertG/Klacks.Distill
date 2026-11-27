// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// A model-facing component was handed a message that may not reach any model: its reference is excluded from AI, its account's
/// effective mode is not Distill, or the reference does not belong to the account. This is a programming error, never a state of the
/// message; it is raised before any provider call. The message carries no data from the message.
/// </summary>
/// <param name="messageRefId">Id of the reference that was refused</param>
public sealed class AiExcludedMessageException(Guid messageRefId)
    : Exception("A message that may not reach a model was handed to a model-facing component")
{
    public Guid MessageRefId { get; } = messageRefId;
}
