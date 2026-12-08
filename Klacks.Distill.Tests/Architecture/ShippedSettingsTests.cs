// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public class ShippedSettingsTests
{
    [Test]
    public void The_shipped_settings_carry_a_usable_microsoft_application_id()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ShippedSettingsFile()));
        var section = document.RootElement.GetProperty(MicrosoftSignInOptions.SectionName);
        var options = new MicrosoftSignInOptions
        {
            ClientId = section.GetProperty(nameof(MicrosoftSignInOptions.ClientId)).GetString() ?? string.Empty,
            Tenant = section.GetProperty(nameof(MicrosoftSignInOptions.Tenant)).GetString() ?? string.Empty,
        };

        options.IsConfigured.ShouldBeTrue();
        Guid.TryParse(options.ClientId, out _).ShouldBeTrue();
        options.Tenant.ShouldBe(MicrosoftSignInOptions.DefaultTenant);
    }
}
