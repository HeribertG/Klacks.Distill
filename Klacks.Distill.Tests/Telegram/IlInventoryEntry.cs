// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// One line of the library inventory: a request type (or a socket type) and the library method that constructs or calls it, the
/// compiler-generated state machines and lambdas folded into their outer method name.
/// </summary>
internal sealed record IlInventoryEntry(string RequestName, string ByMethod);
