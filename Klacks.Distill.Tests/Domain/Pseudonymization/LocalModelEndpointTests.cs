// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The decision that a call stays inside the installation (owner decision Q3: no pseudonymisation then). It rests on the host of the
/// base URL, never on the provider id, with exactly the cases of the Klacks rule: loopback, private networks, link-local,
/// host.docker.internal, *.local and single-label host names are local; a model whose id ends in "cloud" never is; a missing or
/// unparsable URL is not.
/// </summary>
[TestFixture]
public class LocalModelEndpointTests
{
    [TestCase("http://localhost:11434/v1", "llama3", true)]
    [TestCase("http://127.0.0.5:1234", "llama3", true)]
    [TestCase("http://[::1]:11434", "llama3", true)]
    [TestCase("http://10.1.2.3/v1", "llama3", true)]
    [TestCase("http://172.16.0.1/v1", "llama3", true)]
    [TestCase("http://172.31.255.1/v1", "llama3", true)]
    [TestCase("http://192.168.1.20:1234/v1", "qwen", true)]
    [TestCase("http://169.254.1.1/v1", "qwen", true)]
    [TestCase("http://[fd00::5]/v1", "qwen", true)]
    [TestCase("http://host.docker.internal:11434", "llama3", true)]
    [TestCase("http://ai-box.local:11434", "llama3", true)]
    [TestCase("http://ollama:11434/v1", "llama3", true)]
    [TestCase("http://litellm:4000/v1", "gpt-4o", true)]
    [TestCase("http://litellm.:4000/v1", "gpt-4o", true)]
    [TestCase("http://127.0.0.1:4000/v1", "gpt-4o", true)]
    [TestCase("http://litellm.lan:4000/v1", "gpt-4o", false)]
    [TestCase("http://litellm.example.org:4000/v1", "gpt-4o", false)]
    [TestCase("http://172.15.0.1/v1", "llama3", false)]
    [TestCase("http://172.32.0.1/v1", "llama3", false)]
    [TestCase("http://8.8.8.8/v1", "llama3", false)]
    [TestCase("http://[2001:4860::1]/v1", "llama3", false)]
    [TestCase("https://api.openai.com/v1", "gpt", false)]
    [TestCase("https://localhost@api.openai.com/v1", "gpt", false)]
    [TestCase("http://localhost:11434/v1", "gpt-oss:120b-cloud", false)]
    [TestCase("http://localhost:11434/v1", "kimi-k2:1t-CLOUD", false)]
    [TestCase("http://localhost.evil.example/v1", "llama3", false)]
    [TestCase("http://10.0.0.1.evil.example/v1", "llama3", false)]
    [TestCase("http://[::ffff:10.1.2.3]/v1", "llama3", true)]
    [TestCase(null, "llama3", false)]
    [TestCase("", "llama3", false)]
    [TestCase("not a url", "llama3", false)]
    public void IsLocal(string? baseUrl, string model, bool expected)
    {
        LocalModelEndpoint.IsLocal(baseUrl, model).ShouldBe(expected);
    }

    [Test]
    public void A_missing_model_id_does_not_make_a_cloud_model_of_a_local_url()
    {
        LocalModelEndpoint.IsLocal("http://localhost:11434/v1", null).ShouldBeTrue();
    }
}
