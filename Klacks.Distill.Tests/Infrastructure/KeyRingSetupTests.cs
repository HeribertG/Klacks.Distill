// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Architecture;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class KeyRingSetupTests
{
    private const string Secret = "mailbox-secret";
    private const string EncryptedKeyMarker = "encryptedKey";

    [Test]
    public void The_default_path_is_absolute_and_below_the_local_application_data_folder()
    {
        var path = DataProtectionSetup.ResolveKeyRingPath(null);

        Path.IsPathRooted(path).ShouldBeTrue();
        path.ShouldStartWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        path.ShouldEndWith(Path.Combine("Klacks.Distill", "keyring"));
    }

    [Test]
    public void The_default_path_is_not_inside_the_application_or_the_working_copy()
    {
        var path = Path.GetFullPath(DataProtectionSetup.ResolveKeyRingPath(null));

        IsInside(path, AppContext.BaseDirectory).ShouldBeFalse();
        IsInside(path, RepositoryPaths.ApiRoot()).ShouldBeFalse();
        IsInside(path, Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName).ShouldBeFalse();
    }

    [Test]
    public void The_default_path_does_not_depend_on_the_working_directory()
    {
        var original = Environment.CurrentDirectory;
        var before = DataProtectionSetup.ResolveKeyRingPath(null);
        try
        {
            Environment.CurrentDirectory = Path.GetTempPath();

            DataProtectionSetup.ResolveKeyRingPath(null).ShouldBe(before);
        }
        finally
        {
            Environment.CurrentDirectory = original;
        }
    }

    [Test]
    public void A_configured_path_wins_over_the_default()
    {
        var configured = Path.Combine(Path.GetTempPath(), "distill-keyring-override");

        DataProtectionSetup.ResolveKeyRingPath(configured).ShouldBe(configured);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void A_blank_configured_path_falls_back_to_the_default(string configured)
    {
        DataProtectionSetup.ResolveKeyRingPath(configured).ShouldBe(DataProtectionSetup.ResolveKeyRingPath(null));
    }

    [Test]
    public void The_key_ring_is_written_to_the_configured_folder_and_protects_secrets()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-keyring-test-{Guid.NewGuid():N}");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [DataProtectionSetup.KeyRingPathKey] = folder })
                .Build();
            var services = new ServiceCollection();
            services.AddDistillDataProtection(configuration);
            using var provider = services.BuildServiceProvider();
            var protector = new DataProtectionSecretProtector(provider.GetRequiredService<IDataProtectionProvider>());

            var stored = protector.Protect(Secret);

            protector.Unprotect(stored).ShouldBe(Secret);
            var keyFile = Directory.GetFiles(folder, "*.xml").ShouldHaveSingleItem();
            if (OperatingSystem.IsWindows())
            {
                File.ReadAllText(keyFile).ShouldContain(EncryptedKeyMarker);
            }
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static bool IsInside(string path, string root)
    {
        var normalisedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return path.StartsWith(normalisedRoot, StringComparison.OrdinalIgnoreCase);
    }
}
