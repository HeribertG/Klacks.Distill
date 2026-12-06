// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// One write route of a controller, found by reflection.
/// </summary>
/// <param name="Method">The HTTP method</param>
/// <param name="Template">The route template, as <c>api/...</c></param>
/// <param name="Anonymous">True when the action allows anonymous requests</param>
/// <param name="Unrestricted">True when one of its policies needs an unrestricted session</param>
public sealed record WriteRoute(string Method, string Template, bool Anonymous, bool Unrestricted)
{
    public string Key => $"{Method} {Template}";

    public override string ToString() => Key;
}
