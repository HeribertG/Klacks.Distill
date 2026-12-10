// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

type Listener = (...args: never[]) => unknown;

export class FakeEvent<L extends Listener> {
  private readonly listeners: L[] = [];

  addListener = (listener: L): void => {
    this.listeners.push(listener);
  };

  removeListener = (listener: L): void => {
    const index = this.listeners.indexOf(listener);
    if (index >= 0) this.listeners.splice(index, 1);
  };

  hasListener = (listener: L): boolean => this.listeners.includes(listener);

  get count(): number {
    return this.listeners.length;
  }

  emit(...args: Parameters<L>): unknown[] {
    return this.listeners.map((listener) => (listener as unknown as (...values: unknown[]) => unknown)(...args));
  }
}

export class FakeStorageArea {
  private readonly values = new Map<string, unknown>();

  get = async (keys?: string | string[] | null): Promise<Record<string, unknown>> => {
    const wanted = keys === undefined || keys === null ? [...this.values.keys()] : typeof keys === 'string' ? [keys] : keys;
    const result: Record<string, unknown> = {};
    for (const key of wanted) {
      if (this.values.has(key)) result[key] = structuredClone(this.values.get(key));
    }
    return result;
  };

  set = async (items: Record<string, unknown>): Promise<void> => {
    for (const [key, value] of Object.entries(items)) this.values.set(key, structuredClone(value));
  };

  remove = async (keys: string | string[]): Promise<void> => {
    for (const key of typeof keys === 'string' ? [keys] : keys) this.values.delete(key);
  };

  clear = async (): Promise<void> => {
    this.values.clear();
  };

  readonly accessLevels: unknown[] = [];
  accessLevelError: Error | null = null;

  setAccessLevel = async (options: unknown): Promise<void> => {
    this.accessLevels.push(structuredClone(options));
    if (this.accessLevelError !== null) throw this.accessLevelError;
  };

  dump(): Record<string, unknown> {
    return structuredClone(Object.fromEntries(this.values));
  }

  json(): string {
    return JSON.stringify(this.dump());
  }
}

export interface FakeAlarm {
  name: string;
  scheduledTime: number;
}

export interface FakeBadgeCall {
  tabId: number | undefined;
  value: string;
}

export interface FakeTab {
  id: number;
  url?: string;
  openerTabId?: number;
  active?: boolean;
}

export interface FakeNavigationDetails {
  tabId: number;
  frameId: number;
  url: string;
  documentId: string;
}

export interface FakeInjection {
  target: { tabId: number; documentIds?: string[]; frameIds?: number[]; allFrames?: boolean };
  func: (...args: never[]) => unknown;
  args?: unknown[];
  world?: string;
}

export interface FakeContentScript {
  id: string;
  matches?: string[];
  js?: string[];
  runAt?: string;
  allFrames?: boolean;
}

export class FakeChrome {
  readonly calls: string[] = [];

  readonly storage = {
    local: new FakeStorageArea(),
    session: new FakeStorageArea(),
    onChanged: new FakeEvent<(changes: Record<string, { oldValue?: unknown; newValue?: unknown }>, areaName: string) => void>(),
  };

  readonly alarms = {
    active: new Map<string, { delayInMinutes?: number }>(),
    createdCount: 0,
    onAlarm: new FakeEvent<(alarm: FakeAlarm) => void>(),
    create: async (name: string, info: { delayInMinutes?: number }): Promise<void> => {
      this.calls.push('alarms.create');
      this.alarms.active.set(name, { ...info });
      this.alarms.createdCount += 1;
    },
    clear: async (name: string): Promise<boolean> => {
      this.calls.push('alarms.clear');
      return this.alarms.active.delete(name);
    },
    fire: (name: string): void => {
      this.alarms.active.delete(name);
      this.alarms.onAlarm.emit({ name, scheduledTime: 0 });
    },
  };

  readonly idle = {
    detectionIntervalSeconds: null as number | null,
    onStateChanged: new FakeEvent<(state: string) => void>(),
    setDetectionInterval: (seconds: number): void => {
      this.idle.detectionIntervalSeconds = seconds;
    },
    emit: (state: string): void => {
      this.idle.onStateChanged.emit(state);
    },
  };

  readonly action = {
    texts: [] as FakeBadgeCall[],
    colors: [] as FakeBadgeCall[],
    titles: [] as FakeBadgeCall[],
    setBadgeText: async (details: { text: string; tabId?: number }): Promise<void> => {
      this.action.texts.push({ tabId: details.tabId, value: details.text });
    },
    setBadgeBackgroundColor: async (details: { color: string; tabId?: number }): Promise<void> => {
      this.action.colors.push({ tabId: details.tabId, value: details.color });
    },
    setTitle: async (details: { title: string; tabId?: number }): Promise<void> => {
      this.action.titles.push({ tabId: details.tabId, value: details.title });
    },
    textOf: (tabId?: number): string | undefined => this.action.texts.filter((call) => call.tabId === tabId).at(-1)?.value,
    titleOf: (tabId?: number): string | undefined => this.action.titles.filter((call) => call.tabId === tabId).at(-1)?.value,
  };

  readonly tabs = {
    created: [] as Omit<FakeTab, 'id'>[],
    nextTabId: 100,
    activeTab: null as FakeTab | null,
    createError: null as Error | null,
    onRemoved: new FakeEvent<(tabId: number) => void>(),
    create: async (properties: Omit<FakeTab, 'id'>): Promise<FakeTab> => {
      if (this.tabs.createError !== null) throw this.tabs.createError;
      this.tabs.created.push({ ...properties });
      const tab = { ...properties, id: this.tabs.nextTabId };
      this.tabs.nextTabId += 1;
      return tab;
    },
    query: async (): Promise<FakeTab[]> => (this.tabs.activeTab === null ? [] : [{ ...this.tabs.activeTab }]),
    emitRemoved: (tabId: number): void => {
      this.tabs.onRemoved.emit(tabId);
    },
  };

  readonly webNavigation = {
    onCommitted: new FakeEvent<(details: FakeNavigationDetails) => void>(),
    onDOMContentLoaded: new FakeEvent<(details: FakeNavigationDetails) => void>(),
    emitCommitted: (details: FakeNavigationDetails): void => {
      this.webNavigation.onCommitted.emit(details);
    },
    emitDomReady: (details: FakeNavigationDetails): void => {
      this.webNavigation.onDOMContentLoaded.emit(details);
    },
  };

  readonly scripting = {
    executed: [] as FakeInjection[],
    results: [] as unknown[],
    registered: new Map<string, FakeContentScript>(),
    executeScript: async (injection: FakeInjection): Promise<{ frameId: number; result: unknown }[]> => {
      this.scripting.executed.push(injection);
      const next = this.scripting.results.shift();
      if (next instanceof Error) throw next;
      return [{ frameId: 0, result: next }];
    },
    registerContentScripts: async (scripts: FakeContentScript[]): Promise<void> => {
      for (const script of scripts) {
        if (this.scripting.registered.has(script.id)) throw new Error(`Duplicate script ID '${script.id}'`);
        this.scripting.registered.set(script.id, structuredClone(script));
      }
    },
    getRegisteredContentScripts: async (filter?: { ids?: string[] }): Promise<FakeContentScript[]> =>
      [...this.scripting.registered.values()].filter((script) => filter?.ids === undefined || filter.ids.includes(script.id)),
    unregisterContentScripts: async (filter?: { ids?: string[] }): Promise<void> => {
      for (const id of filter?.ids ?? [...this.scripting.registered.keys()]) {
        if (!this.scripting.registered.delete(id)) throw new Error(`Nonexistent script ID '${id}'`);
      }
    },
  };

  readonly permissions = {
    granted: new Set<string>(),
    requestAnswer: true,
    requested: [] as string[][],
    contains: async (permissions: { origins?: string[] }): Promise<boolean> =>
      (permissions.origins ?? []).every((origin) => this.permissions.granted.has(origin)),
    request: async (permissions: { origins?: string[] }): Promise<boolean> => {
      this.calls.push('permissions.request');
      this.permissions.requested.push([...(permissions.origins ?? [])]);
      if (this.permissions.requestAnswer) for (const origin of permissions.origins ?? []) this.permissions.granted.add(origin);
      return this.permissions.requestAnswer;
    },
  };

  readonly runtime = {
    id: 'abcdefghijklmnopabcdefghijklmnop',
    sent: [] as unknown[],
    answer: (() => undefined) as (message: unknown) => unknown,
    optionsPageOpened: 0,
    onMessage: new FakeEvent<(message: unknown, sender: unknown, sendResponse: (response: unknown) => void) => unknown>(),
    onInstalled: new FakeEvent<() => void>(),
    onStartup: new FakeEvent<() => void>(),
    getURL: (path: string): string => `chrome-extension://${this.runtime.id}/${path.replace(/^\//, '')}`,
    sendMessage: async (message: unknown): Promise<unknown> => {
      this.calls.push('runtime.sendMessage');
      this.runtime.sent.push(structuredClone(message));
      return this.runtime.answer(message);
    },
    openOptionsPage: async (): Promise<void> => {
      this.runtime.optionsPageOpened += 1;
    },
  };

  readonly commands = {
    onCommand: new FakeEvent<(command: string, tab?: FakeTab) => void>(),
  };

  readonly i18n = {
    getMessage: (key: string, substitutions?: string | string[]): string =>
      substitutions === undefined ? key : `${key}:${[substitutions].flat().join(',')}`,
  };

  get api(): typeof chrome {
    return this as unknown as typeof chrome;
  }
}

export function installFakeChrome(): FakeChrome {
  const fake = new FakeChrome();
  (globalThis as { chrome?: unknown }).chrome = fake;
  return fake;
}

export function removeFakeChrome(): void {
  delete (globalThis as { chrome?: unknown }).chrome;
}

export async function settle(turns: number = 20): Promise<void> {
  for (let turn = 0; turn < turns; turn += 1) await Promise.resolve();
  await new Promise((resolve) => setTimeout(resolve, 0));
}
