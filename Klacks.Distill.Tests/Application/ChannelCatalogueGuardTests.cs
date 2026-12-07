// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The channel catalogue is the only list of kinds the guide offers (design E7): every <see cref="SourceKind"/> value has exactly one
/// entry, and every text key of every entry exists in the four UI language files, so a new kind cannot be built without the guide
/// knowing it.
/// </summary>
[TestFixture]
public sealed class ChannelCatalogueGuardTests
{
    private static readonly string[] Languages = ["de", "en", "fr", "it"];

    [Test]
    public void Every_source_kind_has_exactly_one_entry() =>
        ChannelCatalogue.Entries.Select(entry => entry.Kind).ShouldBe(Enum.GetValues<SourceKind>(), ignoreOrder: true);

    [Test]
    public void No_kind_is_entered_twice() =>
        ChannelCatalogue.Entries.Select(entry => entry.Kind).Distinct().Count().ShouldBe(ChannelCatalogue.Entries.Count);

    [TestCaseSource(nameof(Languages))]
    public void Every_text_key_exists_in_the_language_file(string language)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(language)));
        var keys = document.RootElement.EnumerateObject().Select(property => property.Name).ToHashSet(StringComparer.Ordinal);

        ChannelCatalogue.AllTextKeys().Where(key => !keys.Contains(key)).ShouldBeEmpty();
    }

    [Test]
    public void Every_text_key_has_a_prefix_the_ui_translates() =>
        ChannelCatalogue.AllTextKeys()
            .Where(key => !key.StartsWith(ChannelSetupTextKeys.GuidePrefix, StringComparison.Ordinal)
                && !key.StartsWith(ChannelSetupTextKeys.KindNamePrefix, StringComparison.Ordinal))
            .ShouldBeEmpty();

    [Test]
    public void The_linked_device_kinds_name_their_helper_and_no_other_kind_does()
    {
        ChannelCatalogue.Entries.Single(entry => entry.Kind == SourceKind.WhatsApp).Helper.ShouldBe(HelperNetwork.WhatsApp);
        ChannelCatalogue.Entries.Single(entry => entry.Kind == SourceKind.Signal).Helper.ShouldBe(HelperNetwork.Signal);
        ChannelCatalogue.Entries.Count(entry => entry.Helper is not null).ShouldBe(2);
    }
}
