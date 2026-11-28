// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The application and domain layers do not know the database libraries: no source file under <c>Application/</c> or <c>Domain/</c>
/// has a <c>using</c> of Entity Framework Core or Npgsql (also not a global, static or alias one) and none names a type of them fully
/// qualified (<c>Microsoft.EntityFrameworkCore.</c> or <c>Npgsql.</c> followed by a name, anywhere in the file, comments included). The
/// project file declares no implicit usings of them either. There are no exceptions.
/// </summary>
[TestFixture]
public partial class PersistenceLibraryGuardTests
{
    private const string ApiProjectFile = "Klacks.Distill.Api.csproj";

    private static readonly string[] GuardedLayers = ["Application", "Domain"];

    [Test]
    public void No_application_or_domain_file_uses_a_database_library()
    {
        var offenders = RepositoryPaths.ApiSourceFiles()
            .Where(path => GuardedLayers.Contains(
                RepositoryPaths.Relative(path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0],
                StringComparer.Ordinal))
            .Where(path => UsesDatabaseLibrary(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_project_file_declares_no_implicit_using_of_a_database_library() =>
        DatabaseLibraryUsingItem().IsMatch(File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), ApiProjectFile))).ShouldBeFalse();

    [TestCase("using Microsoft.EntityFrameworkCore;")]
    [TestCase("using Microsoft.EntityFrameworkCore.Storage;")]
    [TestCase("using Npgsql;")]
    [TestCase("  global using Npgsql;")]
    [TestCase("using static Microsoft.EntityFrameworkCore.EF;")]
    [TestCase("using Db = Microsoft.EntityFrameworkCore.DbUpdateException;")]
    public void The_guard_detects_a_using_of_a_database_library(string source) =>
        UsesDatabaseLibrary($"namespace X;\n{source}\n").ShouldBeTrue();

    [TestCase("var failure = new Microsoft.EntityFrameworkCore.DbUpdateException();")]
    [TestCase("catch (Npgsql.NpgsqlException)")]
    [TestCase("catch (global::Npgsql.PostgresException exception)")]
    [TestCase("Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade facade;")]
    public void The_guard_detects_a_fully_qualified_name_of_a_database_library(string source) =>
        UsesDatabaseLibrary($"namespace X;\nclass Y {{ void Z() {{ {source} }} }}\n").ShouldBeTrue();

    [TestCase("using System.Data.Common;")]
    [TestCase("using Klacks.Distill.Api.Domain.Exceptions;")]
    [TestCase("/// see Microsoft.EntityFrameworkCore in the summary")]
    [TestCase("/// the database library is Npgsql.")]
    [TestCase("var name = MyNpgsql.Thing;")]
    [TestCase("var name = Klacks.Npgsql.Thing;")]
    public void The_guard_ignores_other_usings_and_mere_mentions(string source) =>
        UsesDatabaseLibrary(source).ShouldBeFalse();

    private static bool UsesDatabaseLibrary(string source) =>
        DatabaseLibraryUsing().IsMatch(source) || FullyQualifiedDatabaseLibraryName().IsMatch(source);

    [GeneratedRegex(@"^\s*(global\s+)?using\s+(static\s+)?(\w+\s*=\s*)?(Microsoft\.EntityFrameworkCore|Npgsql)\b", RegexOptions.Multiline)]
    private static partial Regex DatabaseLibraryUsing();

    [GeneratedRegex(@"(?<![\w.])(Microsoft\.EntityFrameworkCore|Npgsql)\.\w")]
    private static partial Regex FullyQualifiedDatabaseLibraryName();

    [GeneratedRegex(@"<Using\s+Include\s*=\s*""(Microsoft\.EntityFrameworkCore|Npgsql)")]
    private static partial Regex DatabaseLibraryUsingItem();
}
