// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// A model id is a path segment of the routes that set the default model and delete a model. A slash cannot be carried in a segment
/// (the server keeps an encoded slash as literal text) and a segment that is only dots is removed by the path normalisation, so
/// such an id would be stored but never reachable again.
/// </summary>
public static class LlmModelIdRules
{
    public const string AddressablePattern = @"^(?!\s*\.+\s*$)[^/]+\z";
}
