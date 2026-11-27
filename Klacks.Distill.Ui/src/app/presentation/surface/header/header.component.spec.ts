// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { ThemeService } from '../../../application/preferences/theme.service';
import { sessionExpiredInterceptor } from '../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../application/session/session.service';
import { settle, typeInto } from '../../../testing/dom.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../toast/toast.service';
import { ChangePasswordDialogComponent } from '../change-password-dialog/change-password-dialog.component';
import { WAIT } from '../../../application/polling/wait.token';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from './header-search.constants';
import { HeaderComponent } from './header.component';

describe('HeaderComponent', () => {
  let http: HttpTestingController;

  const create = () => {
    const storage = {
      read: (key: string) => (key === StorageKeys.LANGUAGE ? 'en' : 'light'),
      write: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: PreferenceStorageService, useValue: storage },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(HeaderComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
  });

  it('shows the product name', () => {
    const { host } = create();

    expect(host.querySelector('.product-name')?.textContent).toBe('Klacks Distill');
  });

  it('marks the current language as pressed and switches the language by the buttons', () => {
    const { fixture, host } = create();
    const setLanguage = vi.spyOn(TestBed.inject(LanguageService), 'setLanguage');
    const [german, english] = Array.from(host.querySelectorAll<HTMLButtonElement>('.language-switch button'));

    expect(german.getAttribute('aria-pressed')).toBe('false');
    expect(english.getAttribute('aria-pressed')).toBe('true');
    expect(german.getAttribute('aria-label')).toBe('Deutsch');

    german.click();
    fixture.detectChanges();

    expect(setLanguage).toHaveBeenCalledWith('de');
    expect(german.getAttribute('aria-pressed')).toBe('true');
    expect(english.getAttribute('aria-pressed')).toBe('false');
  });

  it('offers the dark look while light and toggles the theme on click', () => {
    const { fixture, host } = create();
    const toggle = vi.spyOn(TestBed.inject(ThemeService), 'toggle');
    const button = host.querySelector('#header-theme') as HTMLButtonElement;

    expect(button.getAttribute('aria-label')).toBe('Switch to the dark look');

    button.click();
    fixture.detectChanges();

    expect(toggle).toHaveBeenCalledTimes(1);
    expect(button.getAttribute('aria-label')).toBe('Switch to the light look');
  });

  it('names the sign-out button by its label, so it keeps its name when a narrow window hides the text', () => {
    const { host } = create();
    const button = host.querySelector('#header-sign-out') as HTMLButtonElement;

    expect(button.getAttribute('aria-label')).toBe(TestBed.inject(TranslateService).instant('header.sign-out'));
    expect(button.querySelector('.sign-out-text')?.textContent?.trim()).toBe(TestBed.inject(TranslateService).instant('header.sign-out'));
  });

  describe('session actions', () => {
    const openWith = (result: Promise<unknown>) => {
      const configure = vi.fn();
      const open = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({
        componentInstance: { configure },
        result,
        dismiss: vi.fn(),
      } as unknown as NgbModalRef);
      return { open, configure };
    };

    const settle = async (fixture: ComponentFixture<HeaderComponent>): Promise<void> => {
      await fixture.whenStable();
      fixture.detectChanges();
    };

    it('opens the change-password dialog', () => {
      const { host } = create();
      const { open } = openWith(Promise.resolve(true));

      (host.querySelector('#header-change-password') as HTMLButtonElement).click();

      expect(open.mock.calls[0][0]).toBe(ChangePasswordDialogComponent);
    });

    it('asks first, saying that every sign-in everywhere ends, then signs out and opens the sign-in page', async () => {
      const { fixture, host } = create();
      const { open, configure } = openWith(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await settle(fixture);

      expect(open.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'header.sign-out',
        message: TestBed.inject(TranslateService).instant('header.sign-out-question'),
        confirmKey: 'header.sign-out',
      });
      const request = http.expectOne({ method: 'POST', url: '/api/session/logout' });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(session.state()).toBe('SignedOut');
      expect(navigateByUrl).toHaveBeenCalledWith('/login');
    });

    it('does nothing when the question is cancelled', async () => {
      const { fixture, host } = create();
      openWith(Promise.reject(new Error('dismissed')));

      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await settle(fixture);

      http.expectNone('/api/session/logout');
    });

    it('stays signed in and says so when the sign-out did not reach the API', async () => {
      const { fixture, host } = create();
      openWith(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await settle(fixture);
      http.expectOne('/api/session/logout').error(new ProgressEvent('error'), { status: 0, statusText: '' });
      await settle(fixture);

      expect(showError).toHaveBeenCalledWith(TestBed.inject(TranslateService).instant('header.sign-out-failed'));
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(session.state()).toBe('SignedIn');
    });

    it('signs out only once while a sign-out runs', async () => {
      const { fixture, host } = create();
      openWith(Promise.resolve(true));
      const button = host.querySelector('#header-sign-out') as HTMLButtonElement;

      button.click();
      await settle(fixture);
      expect(button.disabled).toBe(true);
      button.click();
      await settle(fixture);

      const requests = http.match('/api/session/logout');
      expect(requests.length).toBe(1);
      requests[0].flush(null, { status: 204, statusText: 'No Content' });
    });
  });
});

describe('HeaderComponent with the real dialogs', () => {
  let fixture: ComponentFixture<HeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let opened: ReturnType<typeof vi.spyOn>;
  const CURRENT = 'current-password-value';
  const NEXT = 'next-password-value-long';

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(SessionService).state.set('SignedIn');
    opened = vi.spyOn(TestBed.inject(NgbModal), 'open');
    fixture = TestBed.createComponent(HeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const passwordDialog = (): ChangePasswordDialogComponent =>
    (opened.mock.results[0].value as NgbModalRef).componentInstance as ChangePasswordDialogComponent;
  const openChangePassword = async (): Promise<void> => {
    (host.querySelector('#header-change-password') as HTMLButtonElement).click();
    await renderAll(fixture);
  };
  const typePasswords = async (): Promise<void> => {
    typeInto(inModal<HTMLInputElement>('#change-password-current'), CURRENT);
    typeInto(inModal<HTMLInputElement>('#change-password-new'), NEXT);
    typeInto(inModal<HTMLInputElement>('#change-password-repeat'), NEXT);
    await renderAll(fixture);
  };
  const sendChange = async (): Promise<void> => {
    await openChangePassword();
    await typePasswords();
    inModal<HTMLButtonElement>('#change-password-submit').click();
    await renderAll(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      document.documentElement.removeAttribute('lang');
      document.documentElement.removeAttribute('data-theme');
    }
  });

  describe('the password change', () => {
    it('is named by its title', async () => {
      await create();
      await openChangePassword();

      expect(modalAccessibleName()).toBe('Change password');
    });

    it('closes with Esc while nothing runs and keeps no typed password', async () => {
      await create();
      await openChangePassword();
      await typePasswords();
      const dialog = passwordDialog();

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(false);
      expect([dialog.current(), dialog.next(), dialog.repeat()]).toEqual(['', '', '']);
    });

    it('does not close with Esc while the change runs, and cancel is off', async () => {
      await create();
      await sendChange();
      const request = http.expectOne({ method: 'POST', url: '/api/session/password' });

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#change-password-cancel').disabled).toBe(true);
      request.flush(null, { status: 204, statusText: 'No Content' });
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });

    it('closes when the header ends, also while the change runs', async () => {
      await create();
      await sendChange();

      fixture.destroy();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('is closed by the session interceptor on a 401 during the change', async () => {
      await create();
      await sendChange();

      http.expectOne({ method: 'POST', url: '/api/session/password' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await renderAll(fixture);

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalIsOpen()).toBe(false);
    });
  });

  describe('the sign-out question', () => {
    it('is named by its title and closes when the header ends', async () => {
      await create();
      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Sign out');
      expect(inModal('.modal-body').textContent).toContain('in this and in every other browser window');
      expect(inModal('.modal-body').textContent).not.toContain('device');

      fixture.destroy();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });
  });
});

@Component({ selector: 'app-page-stub', template: '' })
class PageStubComponent {}

describe('HeaderComponent search', () => {
  let fixture: ComponentFixture<HeaderComponent>;
  let host: HTMLElement;
  let router: Router;
  let wait: ManualWait;

  const create = async (url: string): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'notes', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: NOTES_HEADER_SEARCH } },
          { path: 'messages', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: MESSAGES_HEADER_SEARCH } },
          { path: 'mailboxes', component: PageStubComponent },
        ]),
        englishTranslation(),
        { provide: WAIT, useValue: wait.wait },
      ],
    });
    useEnglish();
    router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(HeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const navigate = async (url: string): Promise<void> => {
    await router.navigateByUrl(url);
    await settle(fixture);
  };

  const landmark = (): HTMLElement | null => host.querySelector('[role="search"]');
  const input = (): HTMLInputElement => host.querySelector('#header-search') as HTMLInputElement;
  const type = (text: string): void => {
    input().value = text;
    input().dispatchEvent(new Event('input'));
  };
  const pressEnter = async (): Promise<void> => {
    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
  };

  afterEach(() => {
    document.documentElement.removeAttribute('lang');
  });

  it('is hidden on a page without search data, so it is neither shown nor in the tab order', async () => {
    await create('/mailboxes');

    expect(landmark()).toBeNull();
    expect(host.querySelector('input')).toBeNull();
  });

  it('searches the notes on the notes page, as a named search landmark', async () => {
    await create('/notes');

    expect(landmark()?.getAttribute('aria-label')).toBe('Search');
    expect(input().placeholder).toBe('Search notes: sender, subject or text');
    expect(input().getAttribute('aria-label')).toBe('Search notes: sender, subject or text');
    expect(input().getAttribute('maxlength')).toBe('100');
    expect(input().value).toBe('');
  });

  it('searches sender or subject on the messages page', async () => {
    await create('/messages');

    expect(input().placeholder).toBe('Search sender or subject');
  });

  it('shows the term of the address', async () => {
    await create('/notes?q=anna');

    expect(input().value).toBe('anna');
  });

  it('puts the trimmed term into the address after the debounce, and keeps the spaces typed so far', async () => {
    await create('/notes');

    type('anna ');
    await settle(fixture);
    expect(router.url).toBe('/notes');

    wait.elapse();
    await settle(fixture);

    expect(router.url).toBe('/notes?q=anna');
    expect(input().value).toBe('anna ');
  });

  it('puts only the first five words of six typed words into the address, and keeps all six in the field', async () => {
    await create('/notes');

    type('one two  three four five six');
    await pressEnter();

    expect(router.url).toBe('/notes?q=one%20two%20three%20four%20five');
    expect(input().value).toBe('one two  three four five six');
  });

  it('puts the term into the address at once on Enter and removes it when the field is emptied', async () => {
    await create('/messages?q=shop');

    type('club');
    await pressEnter();
    expect(router.url).toBe('/messages?q=club');

    type('   ');
    await pressEnter();
    expect(router.url).toBe('/messages');
  });

  it('replaces the history entry instead of adding one per search', async () => {
    await create('/notes');
    const navigate = vi.spyOn(router, 'navigate');

    type('anna');
    await pressEnter();

    expect(navigate.mock.calls[0][1]).toMatchObject({ replaceUrl: true, queryParamsHandling: 'merge' });
  });

  it('drops a term still waiting for its debounce when another page with a search opens', async () => {
    await create('/notes');

    type('bob');
    await navigate('/messages');

    expect(wait.pendingCount).toBe(0);
    expect(router.url).toBe('/messages');
    expect(input().value).toBe('');
    expect(input().placeholder).toBe('Search sender or subject');
  });

  it('follows the address when it changes from outside, and is cleared when another page opens', async () => {
    await create('/notes?q=anna');

    await navigate('/notes?q=bob');
    expect(input().value).toBe('bob');

    await navigate('/messages');
    expect(input().value).toBe('');
    expect(input().placeholder).toBe('Search sender or subject');

    type('shop');
    await pressEnter();
    await navigate('/notes');
    expect(input().value).toBe('');

    await navigate('/mailboxes');
    expect(landmark()).toBeNull();
  });
});