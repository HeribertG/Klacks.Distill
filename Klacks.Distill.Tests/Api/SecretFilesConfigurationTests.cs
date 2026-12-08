// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SecretFilesConfigurationTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("distill-secrets-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void A_file_per_key_becomes_a_setting_with_double_underscore_as_separator()
    {
        File.WriteAllText(Path.Combine(_folder, "Security__KeyRingCertificatePassword"), "ring-password");
        File.WriteAllText(Path.Combine(_folder, "Distill__Speech__ApiKey"), "k1\n");

        var configuration = new ConfigurationBuilder().AddDistillSecretFiles(_folder).Build();

        configuration["Security:KeyRingCertificatePassword"].ShouldBe("ring-password");
        configuration["Distill:Speech:ApiKey"].ShouldBe("k1");
    }

    [Test]
    public void A_secret_file_wins_over_an_earlier_source()
    {
        File.WriteAllText(Path.Combine(_folder, "Distill__Speech__ApiKey"), "from-file");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Distill:Speech:ApiKey"] = "from-environment" })
            .AddDistillSecretFiles(_folder)
            .Build();

        configuration["Distill:Speech:ApiKey"].ShouldBe("from-file");
    }

    [Test]
    public void Without_a_folder_nothing_is_added()
    {
        var configuration = new ConfigurationBuilder().AddDistillSecretFiles(null).Build();

        configuration.AsEnumerable().ShouldBeEmpty();
    }

    [Test]
    public void A_named_folder_that_does_not_exist_stops_the_start() =>
        Should.Throw<InvalidOperationException>(() =>
            new ConfigurationBuilder().AddDistillSecretFiles(Path.Combine(_folder, "missing")).Build())
        .Message.ShouldContain(SecretFilesConfiguration.DirectoryVariable);
}
