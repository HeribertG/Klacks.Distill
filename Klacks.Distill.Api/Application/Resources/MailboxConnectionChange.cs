// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a change of the connection settings of a password mailbox. The settings are stored only when the test with them
/// connected.
/// </summary>
/// <param name="Saved">True when the new settings are stored</param>
/// <param name="Test">The connection test with the new settings</param>
public sealed record MailboxConnectionChange(bool Saved, SourceConnectionTestResult Test);
