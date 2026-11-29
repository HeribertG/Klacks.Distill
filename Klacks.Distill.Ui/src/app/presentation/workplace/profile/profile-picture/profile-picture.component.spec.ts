// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../../application/session/session.service';
import { PROFILE_PICTURE_MAX_FILE_BYTES } from '../../../../domain/constants/profile-picture.constants';
import type { Mock } from 'vitest';
import { ImageEncoderService } from '../../../../infrastructure/media/image-encoder.service';
import { DecodedImage } from '../../../../domain/models/profile/decoded-image.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { modalAccessibleName, modalIsOpen, noAnimationProvider, renderAll } from '../../../../testing/real-modal.testing';
import {
  FakeDecodedImage,
  fakeDecodedImage,
  fakeEncoder,
  fileOf,
  fileOfSize,
  pngBytes,
  textBytes,
} from '../../../../testing/profile-picture.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ToastService } from '../../../toast/toast.service';
import { ProfilePictureComponent } from './profile-picture.component';

const PICTURE_URL = '/api/profile/picture?v=100';

describe('ProfilePictureComponent', () => {
  let fixture: ComponentFixture<ProfilePictureComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let image: FakeDecodedImage;

  const create = async (hasPicture = false): Promise<void> => {
    image = fakeDecodedImage();
    TestBed.configureTestingModule({
      imports: [ProfilePictureComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), fakeEncoder(image), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const session = TestBed.inject(SessionService);
    session.state.set('SignedIn');
    session.profilePictureInfoKnown.set(true);
    session.setProfilePicture(hasPicture, hasPicture ? 100 : 0);
    fixture = TestBed.createComponent(ProfilePictureComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const decodeMock = () => (TestBed.inject(ImageEncoderService) as unknown as { decode: Mock }).decode;
  const button = (id: string): HTMLButtonElement | null => host.querySelector(`#${id}`);
  const fileInput = (): HTMLInputElement => host.querySelector('#profile-picture-input') as HTMLInputElement;
  const alertText = (): string => textOf(host.querySelector('#profile-picture-error'));

  const pick = async (file: File): Promise<void> => {
    Object.defineProperty(fileInput(), 'files', { value: { item: () => file, length: 1 }, configurable: true });
    fileInput().dispatchEvent(new Event('change'));
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await renderAll(fixture);
  };

  const dropEvent = (type: string, file: File | null): Event => {
    const event = new Event(type, { bubbles: true, cancelable: true });
    Object.defineProperty(event, 'dataTransfer', { value: { files: { item: () => file } } });
    return event;
  };

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    http.verify();
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('shows without a picture the label and a large square zone, not a round preview with the user icon', async () => {
    await create();

    expect(textOf(host.querySelector('h2#profile-picture-header'))).toBe('Profile picture');
    expect(textOf(host.querySelector('#profile-picture-upload-label'))).toBe('Upload profile picture');
    expect(textOf(host.querySelector('#profile-picture-upload-info'))).toBe('Drag a picture file here or click to upload a file.');
    expect(host.querySelector('#profile-picture-upload-area')?.classList.contains('fileupload')).toBe(true);
    expect(host.querySelector('app-profile-avatar')).toBeNull();
    expect(host.querySelector('app-icon-user')).toBeNull();
    expect(host.querySelector('img')).toBeNull();
    expect(textOf(host.querySelector('#profile-picture-hint'))).toBe(
      'JPEG, PNG, GIF or WebP, up to 5 MB. The picture is stored on the Distill server.',
    );
  });

  it('makes the whole zone one real button, named by the label above it, described by its text and the hint', async () => {
    await create();

    const zone = button('profile-picture-upload-area');
    expect(zone?.tagName).toBe('BUTTON');
    expect(zone?.type).toBe('button');
    expect(host.querySelector('#profile-picture-upload-label')?.getAttribute('for')).toBe('profile-picture-upload-area');
    expect(zone?.getAttribute('aria-describedby')).toBe('profile-picture-upload-info profile-picture-hint');
    expect(button('profile-picture-remove')).toBeNull();
    expect(host.querySelectorAll('button').length).toBe(1);
    expect(fileInput().getAttribute('accept')).toBe('image/jpeg,image/png,image/gif,image/webp');
    expect(fileInput().hidden).toBe(true);
  });

  it('shows the stored picture round in its frame with only the remove command, and hides the zone and its label', async () => {
    await create(true);

    expect(host.querySelector('#profile-picture-image-container .picture-frame img')?.getAttribute('src')).toBe(PICTURE_URL);
    expect(host.querySelector('#profile-picture-image-container img')?.getAttribute('width')).toBe('200');
    expect(host.querySelector('#profile-picture-image-container img')?.getAttribute('alt')).toBe('Your profile picture');
    expect(host.querySelector('#profile-picture-upload-area')).toBeNull();
    expect(host.querySelector('#profile-picture-upload-label')).toBeNull();
    const remove = button('profile-picture-remove');
    expect(remove?.getAttribute('aria-label')).toBe('Remove picture');
    expect(remove?.getAttribute('title')).toBe('Remove picture');
    expect(remove?.textContent?.trim()).toBe('');
    expect(host.querySelectorAll('button').length).toBe(1);
  });

  it('opens the file chooser from the zone', async () => {
    await create();
    const click = vi.spyOn(fileInput(), 'click').mockImplementation(() => undefined);

    button('profile-picture-upload-area')?.click();

    expect(click).toHaveBeenCalledTimes(1);
  });

  it('checks a chosen file and opens the crop dialog with the decoded picture, without sending anything', async () => {
    await create();

    await pick(fileOf(pngBytes(800, 600)));

    expect(modalIsOpen()).toBe(true);
    expect(modalAccessibleName()).toBe('Choose the picture area');
    expect(alertText()).toBe('');
    expect(fileInput().value).toBe('');
  });

  it('refuses a file that is not a picture, whatever its name says, and opens no dialog', async () => {
    await create();

    await pick(fileOf(textBytes('<svg xmlns="http://www.w3.org/2000/svg"></svg>'), 'me.png', 'image/png'));

    expect(modalIsOpen()).toBe(false);
    expect(alertText()).toBe('This file is not a picture in a supported format. Choose a JPEG, PNG, GIF or WebP.');
    expect(host.querySelector('#profile-picture-error')?.getAttribute('role')).toBe('alert');
  });

  it('refuses a file over 5 MB with the size in the text', async () => {
    await create();

    await pick(fileOfSize(pngBytes(10, 10), PROFILE_PICTURE_MAX_FILE_BYTES + 1));

    expect(modalIsOpen()).toBe(false);
    expect(alertText()).toBe('The file is larger than 5 MB. Choose a smaller picture.');
  });

  it('refuses a file the browser cannot decode, and clears the refusal at the next try', async () => {
    await create();
    decodeMock().mockResolvedValueOnce(null);

    await pick(fileOf(pngBytes(10, 10)));
    expect(alertText()).toBe('The picture could not be read. Choose another file.');

    await pick(fileOf(pngBytes(10, 10)));
    expect(alertText()).toBe('');
    expect(modalIsOpen()).toBe(true);
  });

  it('accepts a file dropped on the zone, marks the zone while a file is held over it, and takes no drop that is not a file', async () => {
    await create();
    const preview = host.querySelector('#profile-picture-upload-area') as HTMLElement;

    const over = dropEvent('dragover', null);
    preview.dispatchEvent(over);
    fixture.detectChanges();
    expect(over.defaultPrevented).toBe(true);
    expect(preview.classList.contains('dragging')).toBe(true);

    preview.dispatchEvent(new Event('dragleave'));
    fixture.detectChanges();
    expect(preview.classList.contains('dragging')).toBe(false);

    const empty = dropEvent('drop', null);
    preview.dispatchEvent(empty);
    await renderAll(fixture);
    expect(empty.defaultPrevented).toBe(true);
    expect(modalIsOpen()).toBe(false);

    preview.dispatchEvent(dropEvent('drop', fileOf(pngBytes(800, 600))));
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await vi.waitFor(() => expect(modalIsOpen()).toBe(true));
  });

  it('stays busy while a file is checked: the zone is off and a second file is not taken', async () => {
    await create();
    let finish: (value: DecodedImage) => void = () => undefined;
    decodeMock().mockReturnValueOnce(
      new Promise<DecodedImage>((resolve) => (finish = resolve)),
    );

    const first = pick(fileOf(pngBytes(10, 10)));
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(true));
    fixture.detectChanges();
    expect(button('profile-picture-upload-area')?.getAttribute('aria-disabled')).toBe('true');
    expect(button('profile-picture-upload-area')?.disabled).toBe(false);

    fileInput().dispatchEvent(new Event('change'));
    finish(fakeDecodedImage());
    await first;

    expect(modalIsOpen()).toBe(true);
  });

  it('gives the decoded pixels back when the page ends while the file is being checked', async () => {
    await create();
    let finish: (value: DecodedImage) => void = () => undefined;
    decodeMock().mockReturnValueOnce(
      new Promise<DecodedImage>((resolve) => (finish = resolve)),
    );
    Object.defineProperty(fileInput(), 'files', { value: { item: () => fileOf(pngBytes(10, 10)), length: 1 }, configurable: true });
    fileInput().dispatchEvent(new Event('change'));
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(true));

    fixture.destroy();
    finish(image);

    await vi.waitFor(() => expect(image.release).toHaveBeenCalledTimes(1));
    expect(modalIsOpen()).toBe(false);
  });

  it('removes the picture on the server, says so in a toast and goes back to the icon', async () => {
    await create(true);

    button('profile-picture-remove')?.click();
    const request = await vi.waitFor(() => http.expectOne({ method: 'DELETE', url: '/api/profile/picture' }));
    request.flush(null, { status: 204, statusText: 'No Content' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);

    expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Profile picture removed.']);
    expect(host.querySelector('img')).toBeNull();
    expect(button('profile-picture-remove')).toBeNull();
    expect(button('profile-picture-upload-area')).not.toBeNull();
    expect(document.activeElement).toBe(button('profile-picture-upload-area'));
  });

  it('says the picture is saved and moves the focus to the remove command once the dialog has applied it', async () => {
    await create();
    button('profile-picture-upload-area')?.focus();
    await pick(fileOf(pngBytes(800, 600)));
    expect(modalIsOpen()).toBe(true);

    document.body.querySelector<HTMLButtonElement>('#profile-picture-crop-apply')?.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: '/api/profile/picture' }))).flush(null, { status: 204, statusText: 'No Content' });
    (await vi.waitFor(() => http.expectOne('/api/session'))).flush({
      state: 'SignedIn',
      passwordMinLength: 12,
      passwordMaxLength: 128,
      hasProfilePicture: true,
      profilePictureVersion: 7,
    });

    await vi.waitFor(async () => {
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });
    await vi.waitFor(async () => {
      await renderAll(fixture);
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Profile picture saved.']);
    });
    await vi.waitFor(() => expect(document.activeElement?.id).toBe('profile-picture-remove'));
    expect(host.querySelector('#profile-picture-upload-area')).toBeNull();
    expect(host.querySelector('#profile-picture-image-container img')?.getAttribute('src')).toBe('/api/profile/picture?v=7');
  });

  it('puts the focus back on the zone and says nothing when the dialog is cancelled', async () => {
    await create();
    button('profile-picture-upload-area')?.focus();
    await pick(fileOf(pngBytes(800, 600)));

    document.body.querySelector<HTMLButtonElement>('#profile-picture-crop-cancel')?.click();
    await vi.waitFor(() => expect(modalIsOpen()).toBe(false));
    await renderAll(fixture);

    await vi.waitFor(() => expect(document.activeElement).toBe(button('profile-picture-upload-area')));
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
  });

  it('keeps the picture and says in words that the server cannot be reached when the removal fails', async () => {
    await create(true);

    button('profile-picture-remove')?.click();
    const request = await vi.waitFor(() => http.expectOne({ method: 'DELETE', url: '/api/profile/picture' }));
    request.error(new ProgressEvent('error'), { status: 0, statusText: '' });
    await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
    await settle(fixture);

    expect(alertText()).toContain('Distill does not answer');
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    expect(host.querySelector('#profile-picture-image-container img')).not.toBeNull();
    expect(button('profile-picture-upload-area')).toBeNull();
  });
});
