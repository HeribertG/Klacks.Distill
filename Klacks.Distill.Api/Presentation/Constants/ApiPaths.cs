// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Path rules of the API: everything below <see cref="Prefix"/> is API (request guard, session, no UI files, no UI fallback).
/// </summary>
public static class ApiPaths
{
    public const string Prefix = "/api";
    public const string FallbackPattern = "api/{**path}";
}
