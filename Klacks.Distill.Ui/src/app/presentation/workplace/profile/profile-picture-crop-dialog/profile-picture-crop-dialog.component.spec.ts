// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../../application/session/session.service';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { FakeDecodedImage, fakeDecodedImage, fakeEncoder, JPEG_BLOB } from '../../../../testing/profile-picture.testing';
import { ProfilePictureService } from '../../../../application/profile/profile-picture.service';
import { ImageEncoderService } from '../../../../infrastructure/media/image-encoder.service';
import { ProfilePictureCropDialogComponent } from './profile-picture-crop-dialog.component';

const PICTURE = '/api/profile/picture';
const noContent = { status: 204, statusText: 'No Content' };

describe('ProfilePictureCropDialogComponent', () => {
  let fixture: ComponentFixture<ProfilePictureCropDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let image: FakeDecodedImage;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const create = async (): Promise<void> => {
    image = fakeDecodedImage(800, 600);
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ProfilePictureCropDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        fakeEncoder(image),
        englishTranslation(),
        { provide: NgbActiveModal, useValue: activeModal },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const session = TestBed.inject(SessionService);
    session.state.set('SignedIn');
    session.profilePictureInfoKnown.set(true);
    fixture = TestBed.createComponent(ProfilePictureCropDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.image.set(image);
    await settle(fixture);
  };

  const viewport = (): HTMLElement => host.querySelector('#profile-picture-crop-viewport') as HTMLElement;
  const slider = (): HTMLInputElement => host.querySelector('#profile-picture-crop-zoom') as HTMLInputElement;
  const button = (id: string): HTMLButtonElement => host.querySelector(`#${id}`) as HTMLButtonElement;
  const lastRegion = () => image.paint.mock.calls[image.paint.mock.calls.length - 1][1];
  const press = async (key: string): Promise<KeyboardEvent> => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
    viewport().dispatchEvent(event);
    await settle(fixture);
    return event;
  };
  const pointer = async (type: string, x: number, y: number): Promise<void> => {
    viewport().dispatchEvent(new MouseEvent(type, { clientX: x, clientY: y, bubbles: true }));
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('has its title as the name of the dialog and a focusable viewport with a name, a help text and a round mask', async () => {
    await create();

    expect(textOf(host.querySelector('#profile-picture-crop-title'))).toBe('Choose the picture area');
    expect(viewport().getAttribute('tabindex')).toBe('0');
    expect(viewport().getAttribute('role')).toBe('group');
    expect(viewport().getAttribute('aria-label')).toBe('Picture area');
    expect(viewport().getAttribute('aria-describedby')).toBe('profile-picture-crop-help');
    expect(textOf(host.querySelector('#profile-picture-crop-help'))).toContain('arrow keys');
    expect(host.querySelector('.mask')).not.toBeNull();
    expect(host.querySelector('canvas')?.getAttribute('width')).toBe('280');
  });

  it('draws the whole short side of the picture, centred, in the viewport at the start', async () => {
    await create();

    expect(image.paint).toHaveBeenCalled();
    expect(image.paint.mock.calls[0][0]).toBe(host.querySelector('canvas'));
    expect(lastRegion()).toEqual({ x: 100, y: 0, side: 600 });
  });

  it('sets the size of the canvas before it draws and never again afterwards, so the first picture is not wiped', async () => {
    const events: string[] = [];
    for (const side of ['width', 'height'] as const) {
      const original = Object.getOwnPropertyDescriptor(HTMLCanvasElement.prototype, side) as PropertyDescriptor;
      Object.defineProperty(HTMLCanvasElement.prototype, side, {
        configurable: true,
        get: original.get,
        set(value: number) {
          events.push(side);
          original.set?.call(this, value);
        },
      });
    }
    try {
      await create();
      image.paint.mockImplementation(() => {
        events.push('paint');
        return true;
      });
      await press('ArrowLeft');

      const firstPaint = events.indexOf('paint');
      expect(firstPaint).toBeGreaterThan(-1);
      expect(events.slice(firstPaint).filter((event) => event !== 'paint')).toEqual([]);
      expect(events.filter((event) => event !== 'paint').length).toBe(2);
    } finally {
      delete (HTMLCanvasElement.prototype as unknown as Record<string, unknown>)['width'];
      delete (HTMLCanvasElement.prototype as unknown as Record<string, unknown>)['height'];
    }
  });

  it('has a zoom slider with a name and a value text, and two zoom buttons with names and tooltips', async () => {
    await create();

    expect(slider().getAttribute('aria-label')).toBe('Zoom');
    expect(slider().getAttribute('aria-valuetext')).toBe('100 %');
    expect([slider().min, slider().max]).toEqual(['1', '4']);
    expect(button('profile-picture-crop-zoom-in').getAttribute('aria-label')).toBe('Zoom in');
    expect(button('profile-picture-crop-zoom-in').getAttribute('title')).toBe('Zoom in');
    expect(button('profile-picture-crop-zoom-out').getAttribute('aria-label')).toBe('Zoom out');
    expect(button('profile-picture-crop-zoom-out').getAttribute('aria-disabled')).toBe('true');
    expect(button('profile-picture-crop-zoom-in').getAttribute('aria-disabled')).toBe('false');
  });

  it('zooms with the slider and redraws a smaller square', async () => {
    await create();

    slider().value = '2';
    slider().dispatchEvent(new Event('input'));
    await settle(fixture);

    expect(lastRegion()).toEqual({ x: 250, y: 150, side: 300 });
    expect(slider().getAttribute('aria-valuetext')).toBe('200 %');
  });

  it('zooms with the two buttons, which are off at the ends of the range', async () => {
    await create();

    button('profile-picture-crop-zoom-in').click();
    await settle(fixture);
    expect(slider().getAttribute('aria-valuetext')).toBe('110 %');
    expect(button('profile-picture-crop-zoom-out').getAttribute('aria-disabled')).toBe('false');

    slider().value = '4';
    slider().dispatchEvent(new Event('input'));
    await settle(fixture);
    expect(button('profile-picture-crop-zoom-in').getAttribute('aria-disabled')).toBe('true');

    button('profile-picture-crop-zoom-out').click();
    await settle(fixture);
    expect(slider().getAttribute('aria-valuetext')).toBe('390 %');
  });

  it('keeps the focus on a zoom button that reaches its end of the range and ignores a further click', async () => {
    await create();
    slider().value = '3.95';
    slider().dispatchEvent(new Event('input'));
    await settle(fixture);
    const zoomIn = button('profile-picture-crop-zoom-in');
    zoomIn.focus();

    zoomIn.click();
    await settle(fixture);
    expect(zoomIn.getAttribute('aria-disabled')).toBe('true');
    expect(zoomIn.disabled).toBe(false);
    expect(document.activeElement).toBe(zoomIn);

    zoomIn.click();
    await settle(fixture);
    expect(slider().getAttribute('aria-valuetext')).toBe('400 %');
  });

  it('zooms with the keys + and - on the viewport and ignores other keys', async () => {
    await create();

    expect((await press('+')).defaultPrevented).toBe(true);
    expect(slider().getAttribute('aria-valuetext')).toBe('110 %');
    expect((await press('=')).defaultPrevented).toBe(true);
    expect(slider().getAttribute('aria-valuetext')).toBe('120 %');
    expect((await press('-')).defaultPrevented).toBe(true);
    expect(slider().getAttribute('aria-valuetext')).toBe('110 %');
    expect((await press('a')).defaultPrevented).toBe(false);
    expect((await press('Tab')).defaultPrevented).toBe(false);
  });

  it('moves the picture with the arrow keys, but never out of the viewport', async () => {
    await create();

    const right = await press('ArrowRight');
    expect(right.defaultPrevented).toBe(true);
    expect(lastRegion().x).toBeCloseTo(100 - 10 * (600 / 280));
    expect(lastRegion().y).toBe(0);

    for (let step = 0; step < 30; step++) await press('ArrowRight');
    expect(lastRegion().x).toBe(0);

    await press('ArrowLeft');
    expect(lastRegion().x).toBeGreaterThan(0);

    await press('ArrowDown');
    await press('ArrowUp');
    expect(lastRegion().y).toBe(0);
  });

  it('moves the picture by dragging in the viewport', async () => {
    await create();
    slider().value = '2';
    slider().dispatchEvent(new Event('input'));
    await settle(fixture);

    await pointer('pointerdown', 100, 100);
    await pointer('pointermove', 128, 128);
    await pointer('pointerup', 128, 128);
    await pointer('pointermove', 400, 400);

    expect(lastRegion().x).toBeCloseTo(250 - 28 * (300 / 280));
    expect(lastRegion().y).toBeCloseTo(150 - 28 * (300 / 280));
  });

  it('sends the visible square as a JPEG on apply, closes the dialog when the server took it and shows the new version', async () => {
    await create();
    await press('+');

    host.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    await settle(fixture);
    expect(button('profile-picture-crop-apply').disabled).toBe(true);
    expect(button('profile-picture-crop-cancel').disabled).toBe(true);
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }));
    expect(put.request.body).toBe(JPEG_BLOB);
    put.flush(null, noContent);
    (await vi.waitFor(() => http.expectOne('/api/session'))).flush({
      state: 'SignedIn',
      passwordMinLength: 12,
      passwordMaxLength: 128,
      hasProfilePicture: true,
      profilePictureVersion: 5,
    });

    await vi.waitFor(() => expect(activeModal.close).toHaveBeenCalledWith(true));
    const encoder = TestBed.inject(ImageEncoderService) as unknown as { toJpeg: ReturnType<typeof vi.fn> };
    expect(encoder.toJpeg).toHaveBeenCalledWith(image, lastRegion());
  });

  it('does not send twice while it is busy', async () => {
    await create();

    const apply = fixture.componentInstance.apply();
    void fixture.componentInstance.apply();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }));
    put.flush(null, noContent);
    (await vi.waitFor(() => http.expectOne('/api/session'))).flush({ state: 'SignedIn', passwordMinLength: 12, passwordMaxLength: 128 });
    await apply;

    expect(activeModal.close).toHaveBeenCalledTimes(1);
  });

  it('stays open and says in words why when the server refuses, in an alert, and may be tried again', async () => {
    await create();

    host.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }))).flush(null, { status: 413, statusText: 'Payload Too Large' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);

    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toBe('The picture is too large for the server. Choose another picture.');
    expect(host.querySelector('#profile-picture-crop-error')?.getAttribute('role')).toBe('alert');
    expect(activeModal.close).not.toHaveBeenCalled();
    expect(button('profile-picture-crop-apply').disabled).toBe(false);
  });

  it('says nothing for a 401, because the session interceptor reacts', async () => {
    await create();

    host.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }))).flush(null, { status: 401, statusText: 'Unauthorized' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);

    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toBe('');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('ignores a drag started with another button than the primary one', async () => {
    await create();
    slider().value = '2';
    slider().dispatchEvent(new Event('input'));
    await settle(fixture);
    const before = lastRegion();

    viewport().dispatchEvent(new MouseEvent('pointerdown', { clientX: 100, clientY: 100, button: 2, bubbles: true }));
    await pointer('pointermove', 160, 160);

    expect(lastRegion()).toEqual(before);
  });

  it('stays open with the text for a refused picture (400) and for a server that does not answer (0), busy again off', async () => {
    await create();

    host.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }))).flush(null, { status: 400, statusText: 'Bad Request' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);
    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toBe('The server did not accept the picture. Choose another picture.');

    host.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }))).error(new ProgressEvent('error'), { status: 0, statusText: '' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);
    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toContain('Distill does not answer');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('does not stay busy when the export throws: the text says the picture could not be read, and a second try is possible', async () => {
    await create();
    const encoder = TestBed.inject(ImageEncoderService) as unknown as { toJpeg: ReturnType<typeof vi.fn> };
    encoder.toJpeg.mockRejectedValueOnce(new Error('canvas gone'));

    await fixture.componentInstance.apply();
    await settle(fixture);

    expect(fixture.componentInstance.busy()).toBe(false);
    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toBe('The picture could not be read. Choose another file.');
    expect(button('profile-picture-crop-apply').disabled).toBe(false);
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('does not stay busy when the picture service itself throws', async () => {
    await create();
    vi.spyOn(TestBed.inject(ProfilePictureService), 'apply').mockRejectedValueOnce(new Error('unexpected'));

    await fixture.componentInstance.apply();
    await settle(fixture);

    expect(fixture.componentInstance.busy()).toBe(false);
    expect(textOf(host.querySelector('#profile-picture-crop-error'))).toBe('The picture could not be read. Choose another file.');
  });

  it('survives the end of the dialog while the picture is being sent: no error, the pixels are given back once', async () => {
    await create();

    const apply = fixture.componentInstance.apply();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: PICTURE }));
    fixture.destroy();
    put.flush(null, noContent);
    (await vi.waitFor(() => http.expectOne('/api/session'))).flush({ state: 'SignedIn', passwordMinLength: 12, passwordMaxLength: 128 });

    await expect(apply).resolves.toBeUndefined();
    expect(image.release).toHaveBeenCalledTimes(1);
  });

  it('cancels without sending anything', async () => {
    await create();

    button('profile-picture-crop-cancel').click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
  });

  it('gives the decoded picture back when the dialog ends', async () => {
    await create();
    expect(image.release).not.toHaveBeenCalled();

    fixture.destroy();

    expect(image.release).toHaveBeenCalledTimes(1);
  });

  it('cannot apply before it has a picture, and ignores keys and drags without one', async () => {
    TestBed.configureTestingModule({
      imports: [ProfilePictureCropDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), fakeEncoder(), englishTranslation(), { provide: NgbActiveModal, useValue: { close: vi.fn(), dismiss: vi.fn() } }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePictureCropDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);

    expect(button('profile-picture-crop-apply').disabled).toBe(true);
    fixture.componentInstance.zoomBy(0.5);
    await press('ArrowLeft');
    await fixture.componentInstance.apply();
    expect(fixture.componentInstance.view().zoom).toBe(1);
  });
});
