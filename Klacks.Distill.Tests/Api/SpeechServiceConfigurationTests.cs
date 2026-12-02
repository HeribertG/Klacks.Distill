// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The address of the local speech service comes from the configuration and is checked when the API starts: an address the endpoint
/// rule refuses stops the start, so audio or spoken text can never go there; an allowed one is used in its normalised form.
/// </summary>
[TestFixture]
public class SpeechServiceConfigurationTests
{
    [TestCase("http://other-host.example/")]
    [TestCase("http://192.168.1.20:5095/")]
    [TestCase("https://user:secret@stt.example.org/")]
    [TestCase("not an address")]
    public void A_refused_address_stops_the_start(string address)
    {
        using var factory = new DistillApiFactory(speechServiceUrl: address);

        var exception = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        exception.Message.ShouldContain(SpeechServiceOptions.InvalidAddressMessage);
    }

    [Test]
    public void An_allowed_address_is_used_normalised()
    {
        using var factory = new DistillApiFactory(speechServiceUrl: "http://127.0.0.1:5297");
        using var client = factory.CreateClient();

        factory.Services.GetRequiredService<LocalSpeechTarget>().Address.ShouldBe("http://127.0.0.1:5297/");
    }
}
