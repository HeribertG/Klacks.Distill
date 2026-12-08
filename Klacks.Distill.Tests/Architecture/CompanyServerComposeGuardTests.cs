// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Rules of the company-server Compose templates (spec 4.2, owner decision 9 "worst case"): only Caddy publishes ports, only 80 and
/// 443 over TCP; every service drops all capabilities and forbids new privileges; the API and Stt run read-only; the instance's
/// networks to the proxy, the database and the speech service are internal; the API trusts exactly Caddy's address; no secret value
/// and no secret variable is in a template (secrets come as files).
/// </summary>
[TestFixture]
public partial class CompanyServerComposeGuardTests
{
    private static string Template(string name) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, "company-server", "templates", name))
            .Replace("\r\n", "\n");

    [Test]
    public void Only_caddy_publishes_ports_and_only_80_and_443_over_tcp()
    {
        var baseBlocks = ComposeText.ServiceBlocks(Template("compose.base.yaml"));
        var instanceBlocks = ComposeText.ServiceBlocks(Template("instance.compose.yaml"));

        baseBlocks.Where(block => block.Key != "caddy" && block.Value.Contains("ports:")).ShouldBeEmpty();
        instanceBlocks.Where(block => block.Value.Contains("ports:") || block.Value.Contains("expose:")).ShouldBeEmpty();
        var caddyPorts = PortLine().Matches(baseBlocks["caddy"]).Select(match => match.Groups["container"].Value).ToList();
        caddyPorts.ShouldBe(["80/tcp", "443/tcp"]);
    }

    [TestCase("compose.base.yaml", "caddy")]
    [TestCase("compose.base.yaml", "postgres")]
    [TestCase("compose.base.yaml", "distill-stt")]
    [TestCase("instance.compose.yaml", "distill-@@NAME@@")]
    public void Every_service_drops_capabilities_and_forbids_new_privileges(string file, string service)
    {
        var block = ComposeText.ServiceBlocks(Template(file))[service];

        block.ShouldContain("cap_drop: [ALL]");
        block.ShouldContain("no-new-privileges:true");
        block.ShouldContain("read_only: true");
        block.ShouldNotContain("privileged");
        block.ShouldNotContain("network_mode");
        block.ShouldNotContain("docker.sock");
    }

    [Test]
    public void The_instance_networks_to_proxy_database_and_speech_are_internal_with_a_fixed_subnet()
    {
        var text = Template("instance.compose.yaml");

        foreach (var kind in new[] { "proxy", "db", "stt" })
        {
            var start = text.IndexOf($"\n  @@NAME@@_{kind}:", StringComparison.Ordinal);
            start.ShouldBeGreaterThan(0, $"network {kind}");
            var block = text[start..text.IndexOf("\n  @@NAME@@_", start + 1, StringComparison.Ordinal)];
            block.ShouldContain("internal: true");
            block.ShouldContain($"subnet: @@{kind.ToUpperInvariant()}_SUBNET@@");
        }
    }

    [Test]
    public void The_api_trusts_exactly_caddy_and_listens_only_on_its_proxy_address()
    {
        var api = ComposeText.ServiceBlocks(Template("instance.compose.yaml"))["distill-@@NAME@@"];

        api.ShouldContain("Distill__Deployment__TrustedProxyNetwork: @@CADDY_PROXY_IP@@/32");
        api.ShouldContain("Urls: http://@@API_PROXY_IP@@:@@API_PORT@@");
        api.ShouldContain("Distill__Deployment__Mode: Internet");
        api.ShouldContain("DISTILL_SECRETS_DIRECTORY: /run/distill-secrets");
    }

    [Test]
    public void Stt_reads_the_client_key_file_from_a_read_only_folder_mount()
    {
        var stt = ComposeText.ServiceBlocks(Template("compose.base.yaml"))["distill-stt"];

        stt.ShouldContain("Stt__ClientKeyFile: /run/distill-stt/client-keys");
        stt.ShouldContain("- ${DISTILL_COMPANY_ETC:?}/stt/clients:/run/distill-stt:ro");
        stt.ShouldNotContain("/run/distill-stt/client-keys:");
    }

    [TestCase("compose.base.yaml")]
    [TestCase("instance.compose.yaml")]
    public void No_secret_is_written_into_a_template(string file)
    {
        var offenders = Template(file).Split('\n')
            .Where(line => SecretKey().IsMatch(line) && !line.TrimStart().StartsWith('#'))
            .Where(line => !line.Contains("POSTGRES_PASSWORD_FILE") && !line.Contains("DISTILL_SECRETS_DIRECTORY"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [GeneratedRegex(@"^\s*-\s*""[^""]*:(?<container>\d+/(tcp|udp))""\s*$", RegexOptions.Multiline)]
    private static partial Regex PortLine();

    [GeneratedRegex(@"(?i)(password|apikey|api_key|secret|token|connectionstrings)\s*[:=]")]
    private static partial Regex SecretKey();
}
