// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Helpers for specs that open a real ng-bootstrap dialog: the NgbConfig without animation, rendering of the whole
 * application (the dialog lives outside the fixture), Esc on the dialog window, and the accessible name of the dialog.
 */
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NgbConfig } from '@ng-bootstrap/ng-bootstrap';
import { settle } from './dom.testing';

const MODAL_WINDOW = 'ngb-modal-window';

export const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });

export const noAnimationProvider = { provide: NgbConfig, useFactory: withoutAnimation };

export const nextFrame = (): Promise<void> => new Promise((resolve) => requestAnimationFrame(() => resolve()));

export const renderAll = async (fixture: { detectChanges: () => void; whenStable: () => Promise<unknown> }): Promise<void> => {
  TestBed.inject(ApplicationRef).tick();
  await settle(fixture);
  TestBed.inject(ApplicationRef).tick();
};

export const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;

export const modalIsOpen = (): boolean => document.body.querySelector(MODAL_WINDOW) !== null;

export const pressEscapeInModal = async (fixture: { detectChanges: () => void; whenStable: () => Promise<unknown> }): Promise<void> => {
  inModal(MODAL_WINDOW).dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  await nextFrame();
  await renderAll(fixture);
};

export const modalAccessibleName = (): string => {
  const id = inModal(MODAL_WINDOW)?.getAttribute('aria-labelledby') ?? '';
  return (document.getElementById(id)?.textContent ?? '').replace(/\s+/g, ' ').trim();
};
