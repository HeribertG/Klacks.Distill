// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Gives a passkey a new label. A class, not a record, so that no generated ToString can print the label.
/// </summary>
/// <param name="id">The passkey</param>
/// <param name="label">The new label</param>
public sealed class RenamePasskeyCommand(Guid id, string? label) : IRequest<PasskeyOutcome>
{
    public Guid Id { get; } = id;

    public string? Label { get; } = label;
}
