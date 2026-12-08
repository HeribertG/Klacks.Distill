// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A provider playbook the owner can pick while the address chose none.
/// </summary>
/// <param name="Key">The playbook's key</param>
/// <param name="Name">The provider's name in the owner's language</param>
public sealed record SetupPlaybookPickView(string Key, string Name);
