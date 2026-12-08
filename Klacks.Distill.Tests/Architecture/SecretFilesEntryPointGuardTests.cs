// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every entry point that builds a host (the API, the owner reset, the AI key command) reads the secret files, so a container gets
/// the same configuration whichever command runs in it.
/// </summary>
[TestFixture]
public class SecretFilesEntryPointGuardTests
{
    [TestCase("Program.cs")]
    [TestCase("Presentation/Hosting/OwnerResetCommandLine.cs")]
    [TestCase("Presentation/Hosting/AiKeyCommandLine.cs", Ignore = "Task 9")]
    public void The_entry_point_adds_the_secret_files(string relativePath) =>
        File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), relativePath)).ShouldContain(".AddDistillSecretFiles()");
}
