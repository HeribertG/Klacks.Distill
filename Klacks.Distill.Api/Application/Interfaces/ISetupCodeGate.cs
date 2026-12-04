// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The one-time setup code of the internet mode: while no owner exists, the first setup must name it. In the local mode no code is
/// ever required, issued or written.
/// </summary>
public interface ISetupCodeGate
{
    /// <summary>True in the internet mode: the first setup needs the code.</summary>
    bool IsRequired { get; }

    /// <summary>Makes a new code, writes it once to the log and to the code file, and forgets the previous one.</summary>
    void Issue();

    /// <summary>
    /// Compares a candidate with the current code in constant time. A wrong or missing candidate is counted; after the limit a new code
    /// replaces the current one. Without an issued code every candidate is refused.
    /// </summary>
    bool Verify(string? candidate);

    /// <summary>Forgets the code and deletes the code file, after the owner was created.</summary>
    void Retire();
}
