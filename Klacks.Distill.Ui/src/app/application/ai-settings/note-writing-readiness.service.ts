// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small, page-scoped read of the AI providers and models that tells whether the default model can write notes, for the
 * pages that only point to the AI settings (notes, run). It reads once per page, on the first check(). When either read
 * fails (also a 401, which the session interceptor handles), it tells nothing, rather than a wrong warning. Provided by
 * the page component, so the answer ends with the page; nothing is kept in a root service.
 * @param problem - Why the default model cannot write notes; null when it can, before the answer, or when a read failed
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { defaultModelProblem } from '../../domain/helpers/default-model-readiness.helper';
import { DefaultModelProblem } from '../../domain/models/llm/default-model-problem.interface';
import { DataLlmSettingsService } from '../../infrastructure/api/data-llm-settings.service';

@Injectable()
export class NoteWritingReadinessService {
  private readonly llm = inject(DataLlmSettingsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly found = signal<DefaultModelProblem | null>(null);
  private started = false;

  readonly problem = this.found.asReadonly();

  check(): void {
    if (this.started) return;
    this.started = true;
    forkJoin([this.llm.providers(), this.llm.models()])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ([providers, models]) => this.found.set(defaultModelProblem(providers, models)),
        error: () => this.found.set(null),
      });
  }
}
