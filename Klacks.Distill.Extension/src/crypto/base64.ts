// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Standard Base64 with padding, the form the server reads and writes for byte arrays. Decoding accepts only that alphabet in complete
 * groups of four and throws a TypeError otherwise. The built-in Uint8Array Base64 methods are newer than the minimum browser version,
 * so the old text functions carry the bytes.
 * @param bytes - The bytes to encode
 * @param text - Base64 text from the server or from storage
 */
const BASE64_PATTERN = /^[A-Za-z0-9+/]*={0,2}$/;
const BASE64_GROUP_LENGTH = 4;
const BASE64_INVALID = 'base64-invalid';
const CHUNK_BYTES = 0x8000;

export function toBase64(bytes: Uint8Array): string {
  let binary = '';
  for (let offset = 0; offset < bytes.length; offset += CHUNK_BYTES) {
    binary += String.fromCharCode(...bytes.subarray(offset, offset + CHUNK_BYTES));
  }
  return btoa(binary);
}

export function fromBase64(text: string): Uint8Array<ArrayBuffer> {
  if (!BASE64_PATTERN.test(text) || text.length % BASE64_GROUP_LENGTH !== 0) throw new TypeError(BASE64_INVALID);
  let binary: string;
  try {
    binary = atob(text);
  } catch {
    throw new TypeError(BASE64_INVALID);
  }
  const bytes = new Uint8Array(binary.length);
  for (let index = 0; index < binary.length; index += 1) bytes[index] = binary.charCodeAt(index);
  return bytes;
}
