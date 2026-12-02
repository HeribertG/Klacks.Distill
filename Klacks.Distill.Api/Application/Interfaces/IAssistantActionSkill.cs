// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// A skill that asks for an action. It is not read-only and says so; it writes nothing itself and only hands a checked request to
/// <see cref="IAssistantActionProposer"/>. The catalogue admits a skill that is not read-only only through this interface.
/// </summary>
public interface IAssistantActionSkill : IAssistantSkill
{
    AssistantActionKind ActionKind { get; }
}
