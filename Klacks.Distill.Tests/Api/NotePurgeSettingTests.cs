// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Tests.Architecture;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The purge is on by default (owner decision of 2026-11-29) and <c>Distill:NotePurgeEnabled</c> set to false is the emergency brake:
/// the default of the option, the value the running application binds with and without the key, and no shipped settings file that
/// could switch it off unnoticed.
/// </summary>
[TestFixture]
public class NotePurgeSettingTests
{
    private const string Key = "Distill:NotePurgeEnabled";
    private const string KeyName = "NotePurgeEnabled";

    [Test]
    public void The_purge_is_on_by_default()
    {
        new DistillOptions().NotePurgeEnabled.ShouldBeTrue();
    }

    [Test]
    public void The_application_binds_the_key_and_starts_with_the_purge_on()
    {
        using var on = new DistillApiFactory();
        on.Services.GetRequiredService<IOptions<DistillOptions>>().Value.NotePurgeEnabled.ShouldBeTrue();

        using var baseFactory = new DistillApiFactory();
        using var off = baseFactory.WithWebHostBuilder(builder => builder.UseSetting(Key, "false"));
        off.Services.GetRequiredService<IOptions<DistillOptions>>().Value.NotePurgeEnabled.ShouldBeFalse();
    }

    [TestCase("appsettings.json")]
    [TestCase("appsettings.Development.json")]
    public void No_shipped_settings_file_names_the_key(string file)
    {
        File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), file)).ShouldNotContain(KeyName);
    }
}
