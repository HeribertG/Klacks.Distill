// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class UiConfigurationExposureTests
{
    private const string ConfigurationFile = "appsettings.Production.json";
    private const string PlainConfigurationFile = "appsettings.json";
    private const string ConfigurationBody = "secret-configuration-6e1d";
    private const string NestedFolder = "assets";
    private const string ApplicationFolder = "app";
    private const string WebRootFolder = "wwwroot";
    private const string SiblingFolder = "ui";
    private const string RefusalMarker = "web UI is not hosted";
    private const string IndexMarker = "<!-- distill-ui-index-7c3a -->";

    private string _tempRoot = null!;

    [SetUp]
    public void SetUp()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"distill-ui-exposure-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_tempRoot, recursive: true);

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_ui_folder_that_holds_a_configuration_file_is_not_hosted_and_the_log_names_no_path(bool nested)
    {
        var folder = Path.Combine(_tempRoot, SiblingFolder);
        var configFolder = nested ? Path.Combine(folder, NestedFolder) : folder;
        Directory.CreateDirectory(configFolder);
        await File.WriteAllTextAsync(Path.Combine(folder, UiHosting.IndexFile), IndexMarker);
        await File.WriteAllTextAsync(Path.Combine(configFolder, ConfigurationFile), ConfigurationBody);
        using var factory = new DistillApiFactory(uiRootPath: folder);
        using var client = factory.CreateClient();

        var root = await client.GetAsync("/");
        var file = await client.GetAsync("/" + (nested ? NestedFolder + "/" : string.Empty) + ConfigurationFile);

        root.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        file.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await file.Content.ReadAsStringAsync()).ShouldNotContain(ConfigurationBody);
        var logs = string.Join("\n", factory.Logs.AllText);
        logs.ShouldContain(RefusalMarker);
        logs.ShouldNotContain(_tempRoot);
    }

    [Test]
    public void A_folder_without_configuration_files_is_safe()
    {
        var contentRoot = Path.Combine(_tempRoot, ApplicationFolder);
        var folder = Path.Combine(_tempRoot, SiblingFolder);
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(folder);

        UiRootSafety.ExposesConfiguration(folder, contentRoot).ShouldBeFalse();
    }

    [Test]
    public void The_web_root_below_the_content_root_is_safe()
    {
        var contentRoot = Path.Combine(_tempRoot, ApplicationFolder);
        var folder = Path.Combine(contentRoot, WebRootFolder);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(contentRoot, PlainConfigurationFile), ConfigurationBody);

        UiRootSafety.ExposesConfiguration(folder, contentRoot).ShouldBeFalse();
    }

    [TestCase("")]
    [TestCase("/")]
    [TestCase("/.")]
    public void The_content_root_itself_is_never_safe(string suffix)
    {
        var contentRoot = Path.Combine(_tempRoot, ApplicationFolder);
        Directory.CreateDirectory(contentRoot);

        UiRootSafety.ExposesConfiguration(contentRoot + suffix, contentRoot).ShouldBeTrue();
    }

    [Test]
    public void A_folder_that_contains_the_content_root_is_never_safe()
    {
        var contentRoot = Path.Combine(_tempRoot, ApplicationFolder);
        Directory.CreateDirectory(contentRoot);

        UiRootSafety.ExposesConfiguration(_tempRoot, contentRoot).ShouldBeTrue();
    }

    [Test]
    public void A_folder_with_a_configuration_file_directly_in_it_is_never_safe()
    {
        var contentRoot = Path.Combine(_tempRoot, ApplicationFolder);
        var folder = Path.Combine(_tempRoot, SiblingFolder);
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ConfigurationFile), ConfigurationBody);

        UiRootSafety.ExposesConfiguration(folder, contentRoot).ShouldBeTrue();
    }
}
