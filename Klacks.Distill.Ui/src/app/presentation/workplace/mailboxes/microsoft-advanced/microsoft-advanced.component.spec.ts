// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { DataMicrosoftSignInSettingsService } from '../../../../infrastructure/api/data-microsoft-sign-in-settings.service';
import { textOf } from '../../../../testing/dom.testing';
import { MicrosoftAdvancedComponent } from './microsoft-advanced.component';

describe('MicrosoftAdvancedComponent', () => {
  let fixture: ComponentFixture<MicrosoftAdvancedComponent>;
  let host: HTMLElement;
  let stub: Record<'get' | 'set' | 'reset', ReturnType<typeof vi.fn>>;

  const create = (): void => {
    TestBed.configureTestingModule({
      imports: [MicrosoftAdvancedComponent, TranslateModule.forRoot()],
      providers: [{ provide: DataMicrosoftSignInSettingsService, useValue: stub }],
    });
    fixture = TestBed.createComponent(MicrosoftAdvancedComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  };
  const text = (testId: string): string => textOf(host.querySelector(`[data-testid="${testId}"]`));
  const button = (testId: string): HTMLButtonElement => host.querySelector(`[data-testid="${testId}"]`) as HTMLButtonElement;
  const type = (value: string): void => {
    const input = host.querySelector('[data-testid="microsoft-advanced-input"]') as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    stub = { get: vi.fn(), set: vi.fn(), reset: vi.fn() };
  });

  afterEach(() => TestBed.resetTestingModule());

  it('shows the standard state and no own id', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    create();
    expect(text('microsoft-advanced-state')).toBe('mailboxes.advanced.state-standard');
    expect(button('microsoft-advanced-reset').disabled).toBe(true);
  });

  it('shows the own id', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: 'own-id' }));
    create();
    expect(text('microsoft-advanced-state')).toContain('mailboxes.advanced.state-own');
    expect(button('microsoft-advanced-reset').disabled).toBe(false);
  });

  it('says that the sign-in is switched off', () => {
    stub.get.mockReturnValue(of({ ready: false, ownClientId: null }));
    create();
    expect(text('microsoft-advanced-state')).toBe('mailboxes.advanced.state-off');
  });

  it('says so when the settings cannot be read, and shows no state', () => {
    stub.get.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    create();
    expect(host.querySelector('[data-testid="microsoft-advanced-state"]')).toBeNull();
    expect(text('microsoft-advanced-load-error')).toBe('errors.generic');
  });

  it('does not save a malformed id and says at once why', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    create();
    type('has space');
    expect(button('microsoft-advanced-save').disabled).toBe(true);
    expect(text('microsoft-advanced-message')).toBe('mailboxes.advanced.invalid');
    expect(host.querySelector('[data-testid="microsoft-advanced-input"]')?.getAttribute('aria-invalid')).toBe('true');
    expect(stub.set).not.toHaveBeenCalled();
  });

  it('calls neither an empty field nor a well-formed id invalid', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    create();
    const field = host.querySelector('[data-testid="microsoft-advanced-input"]') as HTMLInputElement;
    expect(field.getAttribute('aria-invalid')).toBe('false');
    type('   ');
    expect(host.querySelector('[data-testid="microsoft-advanced-message"]')).toBeNull();
    expect(field.getAttribute('aria-invalid')).toBe('false');
    type(' own-id ');
    expect(host.querySelector('[data-testid="microsoft-advanced-message"]')).toBeNull();
    expect(field.getAttribute('aria-invalid')).toBe('false');
  });

  it('does not save with the Enter key: a change is sent only with the command', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    stub.set.mockReturnValue(of(undefined));
    create();
    type('own-id');
    host.querySelector('[data-testid="microsoft-advanced-input"]')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(stub.set).not.toHaveBeenCalled();
  });

  it('saves a well-formed id, reloads and confirms', () => {
    stub.get.mockReturnValueOnce(of({ ready: true, ownClientId: null })).mockReturnValueOnce(of({ ready: true, ownClientId: 'abc-123' }));
    stub.set.mockReturnValue(of(undefined));
    create();
    type(' abc-123 ');
    button('microsoft-advanced-save').click();
    fixture.detectChanges();
    expect(stub.set).toHaveBeenCalledWith('abc-123');
    expect(text('microsoft-advanced-message')).toBe('mailboxes.advanced.saved');
    expect(text('microsoft-advanced-state')).toContain('mailboxes.advanced.state-own');
    expect((host.querySelector('[data-testid="microsoft-advanced-input"]') as HTMLInputElement).value).toBe('');
  });

  it('shows the refusal of the server as an invalid id and keeps what was typed', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    stub.set.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400 })));
    create();
    type('abc-123');
    button('microsoft-advanced-save').click();
    fixture.detectChanges();
    expect(text('microsoft-advanced-message')).toBe('mailboxes.advanced.invalid');
    expect((host.querySelector('[data-testid="microsoft-advanced-input"]') as HTMLInputElement).value).toBe('abc-123');
    expect(button('microsoft-advanced-save').disabled).toBe(false);
  });

  it('shows the general text when the save fails for another reason', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    stub.set.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403 })));
    create();
    type('abc-123');
    button('microsoft-advanced-save').click();
    fixture.detectChanges();
    expect(text('microsoft-advanced-message')).toBe('errors.generic');
  });

  it('shows no text of its own when the session ended', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    stub.set.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 401 })));
    create();
    type('abc-123');
    button('microsoft-advanced-save').click();
    fixture.detectChanges();
    expect(host.querySelector('[data-testid="microsoft-advanced-message"]')).toBeNull();
  });

  it('goes back to the standard and confirms', () => {
    stub.get.mockReturnValueOnce(of({ ready: true, ownClientId: 'own-id' })).mockReturnValueOnce(of({ ready: true, ownClientId: null }));
    stub.reset.mockReturnValue(of(undefined));
    create();
    button('microsoft-advanced-reset').click();
    fixture.detectChanges();
    expect(stub.reset).toHaveBeenCalledTimes(1);
    expect(text('microsoft-advanced-message')).toBe('mailboxes.advanced.reset-done');
    expect(text('microsoft-advanced-state')).toBe('mailboxes.advanced.state-standard');
  });

  it('takes the message away when the owner types again', () => {
    stub.get.mockReturnValue(of({ ready: true, ownClientId: null }));
    stub.set.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400 })));
    create();
    type('abc-123');
    button('microsoft-advanced-save').click();
    fixture.detectChanges();
    type('abc-1234');
    expect(host.querySelector('[data-testid="microsoft-advanced-message"]')).toBeNull();
  });
});
