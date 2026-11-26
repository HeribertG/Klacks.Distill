// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

[TestFixture]
public class CopyrightHeaderGuardTests
{
    private const string Header = "// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only";

    [Test]
    public void Every_api_source_file_starts_with_the_copyright_header()
    {
        var expected = Encoding.UTF8.GetBytes(Header);

        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path =>
            {
                var bytes = File.ReadAllBytes(path);
                return bytes.Length < expected.Length || !bytes.AsSpan(0, expected.Length).SequenceEqual(expected);
            })
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
