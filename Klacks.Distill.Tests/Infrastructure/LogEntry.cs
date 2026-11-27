// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// One captured log line: where it came from and what it said.
/// </summary>
/// <param name="Category">Logger category of the writer</param>
/// <param name="Template">The message template before the values are filled in; empty when the writer gave none</param>
/// <param name="Message">The formatted message</param>
/// <param name="ExceptionText">The full text of the logged exception; null when none was logged</param>
/// <param name="IsError">True for the level Error and above</param>
internal sealed record LogEntry(string Category, string Template, string Message, string? ExceptionText, bool IsError);
