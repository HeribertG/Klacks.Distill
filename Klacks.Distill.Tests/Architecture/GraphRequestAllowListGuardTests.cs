// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Infrastructure.Graph;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The Graph client may send only two fixed read requests on one fixed host (the message lookup selecting only id, webLink,
/// parentFolderId and receivedDateTime, and the id of the well-known folder Inbox or Deleted Items), follow no redirect and log no address; only the two constants files name the Graph host, and only the client and its setup use the named HTTP client
/// (decision D14). Like the Slack method allow-list, this fails on the first write path anyone adds.
/// </summary>
[TestFixture]
public partial class GraphRequestAllowListGuardTests
{
    private const string ClientFile = "MicrosoftGraphMailClient.cs";
    private const string SetupFile = "GraphHttpClientSetup.cs";
    private const string ConstantsFile = "GraphApiConstants.cs";
    private const string ShapeFile = "GraphRequestShape.cs";
    private const string IdentityConstantsFile = "MicrosoftIdentityConstants.cs";

    [Test]
    public void The_client_asks_only_the_two_fixed_read_requests()
    {
        GraphApiConstants.BaseAddress.ShouldBe("https://graph.microsoft.com/v1.0/");
        GraphApiConstants.MessagesPath.ShouldBe("me/messages");
        GraphApiConstants.MaxMatches.ShouldBe(10);
        GraphApiConstants.MailFoldersPath.ShouldBe("me/mailFolders/");
        new[] { GraphApiConstants.InboxFolder, GraphApiConstants.DeletedItemsFolder }.ShouldBe(["inbox", "deleteditems"]);
    }

    [Test]
    public void No_body_or_content_field_is_ever_selected()
    {
        GraphApiConstants.SelectedFields.Split(',').ShouldBe(["id", "webLink", "parentFolderId", "receivedDateTime"]);
        GraphApiConstants.FolderSelectedFields.ShouldBe("id");
    }

    [Test]
    public void The_client_sends_only_get_and_its_setup_follows_no_redirect_and_removes_the_loggers()
    {
        var client = Source(ClientFile);
        client.ShouldContain("HttpMethod.Get");
        WriteCall().IsMatch(client).ShouldBeFalse();
        var setup = Source(SetupFile);
        setup.ShouldContain("AllowAutoRedirect = false");
        setup.ShouldContain("RemoveAllLoggers()");
    }

    [Test]
    public void The_public_client_checks_every_request_against_the_one_allowed_shape()
    {
        PublicShapeCheck().IsMatch(Source(ClientFile)).ShouldBeTrue();
    }

    [Test]
    public void Only_the_two_constants_files_name_the_graph_host_in_a_string()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) is not (ConstantsFile or IdentityConstantsFile) && GraphHostLiteral().IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Only_the_graph_client_and_its_setup_use_the_graph_http_client()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => Path.GetFileName(path) is not (ConstantsFile or ClientFile or SetupFile or ShapeFile) && GraphHttpClientUse().IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("await client.PostAsync(uri, content);")]
    [TestCase("new HttpRequestMessage(HttpMethod.Patch, uri);")]
    [TestCase("client.DeleteAsync(uri)")]
    public void The_guard_detects_a_write_call(string source)
    {
        WriteCall().IsMatch(source).ShouldBeTrue();
    }

    [Test]
    public void The_graph_files_never_name_a_write_or_the_read_state()
    {
        foreach (var file in new[] { ClientFile, SetupFile, ConstantsFile, ShapeFile })
        {
            var source = Source(file);
            ReadStateOrWrite().IsMatch(source).ShouldBeFalse(file);
        }
    }

    [TestCase("var body = new { isRead = true };")]
    [TestCase("new HttpMethod(\"PATCH\")")]
    [TestCase("\"me/messages/{id}/move\"")]
    public void The_guard_detects_a_read_state_or_write_name(string source)
    {
        ReadStateOrWrite().IsMatch(source).ShouldBeTrue();
    }

    [GeneratedRegex(@"isRead|\bPATCH\b|/send|/move|/copy|createReply|createForward", RegexOptions.IgnoreCase)]
    private static partial Regex ReadStateOrWrite();

    private static string Source(string fileName) =>
        File.ReadAllText(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == fileName));

    [GeneratedRegex(@"HttpMethod\.(?:Post|Put|Patch|Delete)\b|\b(?:PostAsync|PutAsync|PatchAsync|DeleteAsync|PostAsJsonAsync|PutAsJsonAsync)\b")]
    private static partial Regex WriteCall();

    [GeneratedRegex("\"[^\"\\r\\n]*graph\\.microsoft\\.com[^\"\\r\\n]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex GraphHostLiteral();

    [GeneratedRegex(@"public\s+MicrosoftGraphMailClient\s*\([^)]*\)\s*:\s*this\s*\([^)]*\bGraphRequestShape\.IsAllowed\s*\)")]
    private static partial Regex PublicShapeCheck();

    [GeneratedRegex(@"\bGraphApiConstants\s*\.\s*(?:HttpClientName|BaseAddress)\b")]
    private static partial Regex GraphHttpClientUse();
}
