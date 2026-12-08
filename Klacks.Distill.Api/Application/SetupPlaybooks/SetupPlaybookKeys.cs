// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The keys of the setup playbooks the code names itself, and how a playbook file is named inside the assembly.
/// </summary>
public static class SetupPlaybookKeys
{
    public const string MailGeneric = "mail-generic";
    public const string MailMicrosoft = "mail-microsoft";
    public const string MailHostPoint = "mail-hostpoint";
    public const string ResourcePrefix = "Klacks.Distill.Api.SetupPlaybooks.";
    public const string ResourceSuffix = ".json";
}
