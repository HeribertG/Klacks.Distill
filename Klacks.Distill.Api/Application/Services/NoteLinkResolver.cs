// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Picks the link builder of a source kind. A kind without a builder (mail in this stage) or a missing source gives null, and the UI
/// shows no open button. Registered as a singleton.
/// </summary>
/// <param name="builders">One builder per source kind</param>
public sealed class NoteLinkResolver(IEnumerable<INoteLinkBuilder> builders)
{
    private readonly Dictionary<SourceKind, INoteLinkBuilder> _builders = builders.ToDictionary(builder => builder.Kind);

    public string? For(NoteLinkSource? source) =>
        source is not null && _builders.TryGetValue(source.Kind, out var builder) ? builder.Build(source) : null;
}
