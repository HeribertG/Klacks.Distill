// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Outcome of <see cref="InstallGuideReferenceChecker"/>: every reference that does not exist in the repository, and how many
/// repository paths, server commands and script flags were checked (so a broken parser cannot pass by checking nothing).
/// </summary>
internal sealed record InstallGuideCheckResult(IReadOnlyList<string> Problems, int CheckedPaths, int CheckedCommands, int CheckedFlags);
