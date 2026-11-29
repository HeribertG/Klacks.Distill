// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// How to start a helper: the verified absolute file, its working directory (the store folder) and the whole environment it gets.
/// There is deliberately no field for arguments (decision P8): no secret can ever reach a process argument.
/// </summary>
public sealed record HelperLaunchRequest(string FileName, string WorkingDirectory, IReadOnlyDictionary<string, string> Environment);
