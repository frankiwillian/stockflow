import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { Lock } from '../app/auth/browser';
import { TokenResponse } from '../app/auth/session';
import { Role, SESSION_KEY, SavedSession } from '../app/auth/session-store';

/** A token with the dates of the Api. The clock of the server is wrong on purpose: only the difference matters. */
export function jwt(id: string, minutes = 15): string {
  const iat = 1_000_000;
  const payload = btoa(JSON.stringify({ iat, exp: iat + minutes * 60, jti: id }));
  return `header.${payload}.signature`;
}

export function tokens(id: string, userName = 'gestor', role: Role = 'Manager'): TokenResponse {
  return { accessToken: jwt(id), refreshToken: `refresh-${id}`, userName, role };
}

export function save(userName = 'gestor', role: Role = 'Manager', refreshToken = 'refresh-0') {
  localStorage.setItem(SESSION_KEY, JSON.stringify({ refreshToken, userName, role }));
}

export function saved(): SavedSession | null {
  return JSON.parse(localStorage.getItem(SESSION_KEY) ?? 'null') as SavedSession | null;
}

/** What the browser does among the tabs: one at a time, in order. */
export function sharedLock(): Lock {
  let last: Promise<unknown> = Promise.resolve();
  return (work) => {
    const mine = last.then(work, work);
    last = mine.catch(() => undefined);
    return mine;
  };
}

/** Lets the pending promises run. */
export async function settle(): Promise<void> {
  for (let i = 0; i < 20; i++) {
    await Promise.resolve();
  }
}

export async function expectCall(api: HttpTestingController, url: string): Promise<TestRequest> {
  await settle();
  return api.expectOne(url);
}

export function refuse(call: TestRequest, status: number, code = 'any', statusText = 'No'): void {
  call.flush({ code }, { status, statusText });
}

export function tokenOf(call: TestRequest): string | null {
  return call.request.headers.get('Authorization');
}
