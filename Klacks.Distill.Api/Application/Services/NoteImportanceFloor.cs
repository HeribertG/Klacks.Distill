// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one place that keeps a request or a reply from being filed as noise.
/// </summary>
internal static class NoteImportanceFloor
{
    internal static int Apply(NoteKind kind, int importance) =>
        kind is NoteKind.Request or NoteKind.Reply ? Math.Max(importance, DistillerDefaults.MinImportanceOfRequestOrReply) : importance;
}
