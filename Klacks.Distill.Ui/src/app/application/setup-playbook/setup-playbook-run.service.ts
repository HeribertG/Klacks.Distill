// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Holds the run of the setup playbook the owner is in. It follows the channel setup guide: when the guide's bubble stands at a kind
 * of channel, a run for that kind is started on the server; when the guide leaves the kind, the run is ended; when it moves to
 * another kind, a new run replaces the old one. The server moves the run from what the add dialogs answer, so the run is read again
 * after such a request (see the refresh interceptor) and after a language switch. An answer that arrives after the guide left, or
 * that names another kind than the guide stands at, is not shown. A failed read keeps the shown run; a failed start shows none.
 * While no run is shown (the start failed, or the server lost the run), the next refresh starts one again instead of reading.
 * A refresh asked for while a start is open is read once when the start answered.
 * When the run hands over to the assistant (a pending fallback) and an AI is set up, the assistant is asked for help once per
 * handover, as soon as no other turn runs; the run is read again when that turn ended. Without an AI nothing is asked.
 * @param run - The run as the server last answered it, null when the guide stands at no kind
 * @param refresh - Reads the run again, or starts it again when none is shown, only while the guide stands at a kind
 * @param pick - Switches the run to a provider playbook the owner chose, then reads it again
 * @param aiReady - An AI is set up, so the assistant can take over where a playbook ends
 */
import { computed, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { SetupPlaybookFallback } from '../../domain/models/setup-playbook/setup-playbook-fallback.interface';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';
import { DataSetupPlaybookService } from '../../infrastructure/api/data-setup-playbook.service';
import { AssistantTurnService } from '../assistant/assistant-turn.service';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { LanguageService } from '../preferences/language.service';

const CHANNEL_VIEW = 'channel';

@Injectable({ providedIn: 'root' })
export class SetupPlaybookRunService {
  private readonly api = inject(DataSetupPlaybookService);
  private readonly guide = inject(ChannelSetupGuideService);
  private readonly language = inject(LanguageService);
  private readonly turns = inject(AssistantTurnService);
  private readonly state = signal<SetupPlaybookRun | null>(null);
  private kind: SourceKind | null = null;
  private generation = 0;
  private starting = false;
  private refreshAsked = false;
  private askedSerial: number | null = null;

  readonly run = this.state.asReadonly();
  readonly aiReady = computed(() => this.guide.overview()?.aiReady === true);

  constructor() {
    effect(() => {
      const kind = this.guide.view() === CHANNEL_VIEW ? this.guide.current() : null;
      untracked(() => this.follow(kind));
    });
    let created = true;
    effect(() => {
      this.language.language();
      if (created) {
        created = false;
        return;
      }
      untracked(() => this.refresh());
    });
    effect(() => {
      const fallback = this.state()?.fallback ?? null;
      const free = this.aiReady() && !this.turns.running();
      untracked(() => this.help(fallback, free));
    });
  }

  refresh(): void {
    const kind = this.kind;
    if (kind === null) return;
    if (this.starting) {
      this.refreshAsked = true;
      return;
    }
    if (this.state() === null) {
      this.start(kind);
      return;
    }
    const generation = this.generation;
    this.api.run(this.language.language()).subscribe({
      next: (run) => {
        if (generation === this.generation) this.state.set(run?.kind === kind ? run : null);
      },
      error: () => undefined,
    });
  }

  pick(key: string): void {
    if (this.kind === null) return;
    this.api.pick(key).subscribe({ next: () => this.refresh(), error: () => undefined });
  }

  private help(fallback: SetupPlaybookFallback | null, free: boolean): void {
    if (fallback === null || !fallback.pending || !free || fallback.serial === this.askedSerial) return;
    const serial = fallback.serial;
    this.askedSerial = serial;
    void this.turns.askSetupHelp().then((sent) => {
      if (sent) this.refresh();
      else if (this.askedSerial === serial) this.askedSerial = null;
    });
  }

  private follow(kind: SourceKind | null): void {
    if (kind === this.kind) return;
    this.kind = kind;
    this.generation++;
    this.starting = false;
    this.state.set(null);
    if (kind === null) {
      this.api.end().subscribe({ error: () => undefined });
      return;
    }
    this.start(kind);
  }

  private start(kind: SourceKind): void {
    const generation = this.generation;
    this.starting = true;
    this.refreshAsked = false;
    this.askedSerial = null;
    this.api.start(kind, this.language.language()).subscribe({
      next: (run) => {
        if (generation !== this.generation) return;
        this.starting = false;
        this.state.set(run);
        if (this.refreshAsked) this.refresh();
      },
      error: () => {
        if (generation === this.generation) this.starting = false;
      },
    });
  }
}
