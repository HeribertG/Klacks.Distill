// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Holds the run of the setup playbook the owner is in. It follows the channel setup guide: when the guide's bubble stands at a kind
 * of channel, a run for that kind is started on the server; when the guide leaves the kind, the run is ended; when it moves to
 * another kind, a new run replaces the old one. The server moves the run from what the add dialogs answer, so the run is read again
 * after such a request (see the refresh interceptor). An answer that arrives after the guide left is ignored. A failed read keeps
 * the shown run; a failed start shows none.
 * @param run - The run as the server last answered it, null when the guide stands at no kind
 * @param refresh - Reads the run again, only while the guide stands at a kind
 * @param pick - Switches the run to a provider playbook the owner chose, then reads it again
 */
import { effect, inject, Injectable, signal, untracked } from '@angular/core';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';
import { DataSetupPlaybookService } from '../../infrastructure/api/data-setup-playbook.service';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { LanguageService } from '../preferences/language.service';

const CHANNEL_VIEW = 'channel';

@Injectable({ providedIn: 'root' })
export class SetupPlaybookRunService {
  private readonly api = inject(DataSetupPlaybookService);
  private readonly guide = inject(ChannelSetupGuideService);
  private readonly language = inject(LanguageService);
  private readonly state = signal<SetupPlaybookRun | null>(null);
  private kind: SourceKind | null = null;
  private generation = 0;

  readonly run = this.state.asReadonly();

  constructor() {
    effect(() => {
      const kind = this.guide.view() === CHANNEL_VIEW ? this.guide.current() : null;
      untracked(() => this.follow(kind));
    });
  }

  refresh(): void {
    if (this.kind === null) return;
    const generation = this.generation;
    this.api.run(this.language.language()).subscribe({
      next: (run) => {
        if (generation === this.generation) this.state.set(run);
      },
      error: () => undefined,
    });
  }

  pick(key: string): void {
    if (this.kind === null) return;
    this.api.pick(key).subscribe({ next: () => this.refresh(), error: () => undefined });
  }

  private follow(kind: SourceKind | null): void {
    if (kind === this.kind) return;
    this.kind = kind;
    const generation = ++this.generation;
    if (kind === null) {
      this.state.set(null);
      this.api.end().subscribe({ error: () => undefined });
      return;
    }
    this.api.start(kind, this.language.language()).subscribe({
      next: (run) => {
        if (generation === this.generation) this.state.set(run);
      },
      error: () => {
        if (generation === this.generation) this.state.set(null);
      },
    });
  }
}
