// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The filters that the note list, its counts and "mark all shown done" share. Every filter is optional; they combine with AND.
/// <see cref="Search"/> keeps only notes whose title, summary, expected action, sender, subject or account name contains every word.
/// <see cref="ReceivedBefore"/> keeps notes received strictly before that instant (any offset; compared in UTC; a value without an
/// offset is read in the server's local time, so clients send <c>Z</c> or an offset). <see cref="Service"/> keeps only notes whose
/// stored service verdict is Verified for that key of <see cref="Domain.Constants.KnownServices"/> (a forged mail is never listed under
/// the service it pretends to be).
/// </summary>
public class NoteSelection
{
    [Range(DistillerDefaults.MinImportance, DistillerDefaults.MaxImportance)]
    public int? MinImportance { get; set; }

    [EnumDataType(typeof(NoteKind))]
    public NoteKind? Kind { get; set; }

    public Guid? AccountId { get; set; }

    public bool? HasDeadline { get; set; }

    [SearchText]
    public string? Search { get; set; }

    public DateTimeOffset? ReceivedBefore { get; set; }

    [KnownServiceKey]
    public string? Service { get; set; }
}
