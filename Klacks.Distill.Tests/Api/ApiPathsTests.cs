// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class ApiPathsTests
{
    [TestCase("/api", true)]
    [TestCase("/api/", true)]
    [TestCase("/api/x.js", true)]
    [TestCase("/API/x.js", true)]
    [TestCase("/Api/Notes", true)]
    [TestCase("//api/x.js", true)]
    [TestCase("///api/x.js", true)]
    [TestCase("//API", true)]
    [TestCase("/api//x", true)]
    [TestCase("/apix/x.js", false)]
    [TestCase("/apix", false)]
    [TestCase("/x/api/y.js", false)]
    [TestCase("/x/api", false)]
    [TestCase("/api./x", false)]
    [TestCase("/api /x", false)]
    [TestCase("/notizen", false)]
    [TestCase("/", false)]
    [TestCase("//", false)]
    [TestCase("", false)]
    public void Only_a_path_whose_first_non_empty_segment_is_api_is_an_api_path(string path, bool expected)
    {
        ApiPaths.IsApiPath(new PathString(path)).ShouldBe(expected, path);
    }

    [TestCase("/api", true)]
    [TestCase("/api/x.js", true)]
    [TestCase("/API/x.js", true)]
    [TestCase("//api/x.js", false)]
    [TestCase("///api", false)]
    [TestCase("/apix", false)]
    [TestCase("/", false)]
    [TestCase("", false)]
    public void Only_a_path_that_starts_with_the_api_prefix_itself_is_canonical(string path, bool expected)
    {
        ApiPaths.IsCanonicalApiPath(new PathString(path)).ShouldBe(expected, path);
    }
}
