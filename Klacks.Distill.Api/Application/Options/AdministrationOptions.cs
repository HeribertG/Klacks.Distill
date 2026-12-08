// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Distill:Administration</c>: what the operator of a company server decides outside the web interface. Set only by
/// configuration (the container environment), so no signed-in session can change it.
/// </summary>
public sealed class AdministrationOptions
{
    public const string SectionName = "Distill:Administration";

    /// <summary>True: AI providers can be read but not added, changed, deleted or discovered (the IT chose them).</summary>
    public bool ProviderSettingsLocked { get; set; }
}
