// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Carries the click of an explain icon to the assistant bar: the icon asks for a topic, the bar sends the fixed question of that
 * topic. The bar attaches itself while it is there and tells whether a turn runs; without a bar (no shell, signed out) the icons
 * are not available, and while a turn runs they wait, so a click is never lost silently. Only the topic travels, never a text of
 * the page. A bar detaches only itself, so a bar that goes away late never takes the icons from a newer one.
 * @param available - An assistant bar is there to take a question
 * @param busy - The assistant answers a question now
 * @param questions - The topics the icons asked for, in order
 */
import { computed, Injectable, Signal, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { ExplainTopic } from '../../domain/models/assistant/explain-topic.type';

@Injectable({ providedIn: 'root' })
export class AssistantExplainService {
  private readonly attachedBusy = signal<Signal<boolean> | null>(null);
  private readonly requests = new Subject<ExplainTopic>();

  readonly available = computed(() => this.attachedBusy() !== null);
  readonly busy = computed(() => this.attachedBusy()?.() ?? false);
  readonly questions = this.requests.asObservable();

  attach(busy: Signal<boolean>): void {
    this.attachedBusy.set(busy);
  }

  detach(busy: Signal<boolean>): void {
    if (this.attachedBusy() === busy) this.attachedBusy.set(null);
  }

  ask(topic: ExplainTopic): boolean {
    if (!this.available() || this.busy()) return false;
    this.requests.next(topic);
    return true;
  }
}
