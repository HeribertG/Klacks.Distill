// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The four languages every text of a setup playbook is written in.
/// </summary>
public static class SetupPlaybookLanguages
{
    public const string German = "de";
    public const string English = "en";
    public const string French = "fr";
    public const string Italian = "it";

    public static IReadOnlyList<string> All { get; } = [German, English, French, Italian];
}
