import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { Location } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom, timeout } from 'rxjs';
import { SLEEPS } from '../wake-up';
import { LOAD_PAGE, SESSION_LOCK } from './browser';
import { Role, SESSION_KEY, SessionStore, User } from './session-store';

export interface TokenResponse {
  accessToken: string;
  refreshToken: string;
  userName: string;
  role: Role;
}

/** Marks the calls that take care of their own token, so the interceptor leaves them alone. */
export const WITHOUT_SESSION = new HttpContextToken<boolean>(() => false);

/** How long before the end the access token is renewed. */
const MARGIN_MS = 30_000;

/** How long one call can hold the lock of the other tabs. */
const CALL_LIMIT_MS = 15_000;

/** The first call after the demonstration slept waits for the Api and the database to wake up. */
const WAKING_CALL_LIMIT_MS = 90_000;

const CONFLICT_RETRIES = 3;
const CONFLICT_PAUSE_MS = 300;

/**
 * Who is using the app. The Api trades each refresh token only once and ends the session when one comes back
 * (ADR 0009), so every trade happens inside a lock that all the tabs share.
 */
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly location = inject(Location);
  private readonly store = inject(SessionStore);
  private readonly lock = inject(SESSION_LOCK);
  private readonly loadPage = inject(LOAD_PAGE);
  private readonly callLimit = inject(SLEEPS) ? WAKING_CALL_LIMIT_MS : CALL_LIMIT_MS;

  private readonly currentUser = signal<User | null>(this.store.read());
  private access: { token: string; renewAt: number } | null = null;
  private renewing: Promise<string | null> | null = null;
  private isLeaving = false;

  readonly user = this.currentUser.asReadonly();

  constructor() {
    window.addEventListener('storage', (event) => {
      // The key is null when somebody clears everything.
      if (event.key === SESSION_KEY || event.key === null) {
        this.followOtherTabs();
      }
    });

    // The back button can bring a frozen page of before the logout.
    window.addEventListener('pageshow', (event) => {
      if (event.persisted && this.isLeaving) {
        this.goTo('/');
      } else if (event.persisted) {
        this.followOtherTabs();
      }
    });
  }

  /** What to show. The Api decides again in each call. */
  can(action: { roles: readonly Role[] }): boolean {
    const user = this.user();
    return user !== null && action.roles.includes(user.role);
  }

  async login(userName: string, password: string): Promise<void> {
    const tokens = await this.call<TokenResponse>('/api/auth/login', { userName, password });
    await this.lock(async () => this.accept(tokens));
  }

  /** Ends the session here and in the other tabs, even if the Api does not answer. */
  async logout(): Promise<void> {
    // The Api only accepts a logout with a valid access token.
    const token = await this.accessToken().catch(() => null);
    await this.lock(async () => {
      if (token) {
        await this.call('/api/auth/logout', null, token).catch(() => undefined);
      }
      // Another person may have just entered in another tab.
      if (this.store.read()?.userName === this.currentUser()?.userName) {
        this.store.clear();
      }
    });
    this.goTo('/entrar');
  }

  /** A token that is good for a call now, or null when the session is over and the page is leaving. */
  async accessToken(): Promise<string | null> {
    return this.access && Date.now() < this.access.renewAt ? this.access.token : this.renew();
  }

  /** Another token after the Api refused this one, for example because it restarted with another key. */
  async replace(refused: string): Promise<string | null> {
    if (this.access?.token === refused) {
      this.access = null;
    }
    return this.accessToken();
  }

  private renew(): Promise<string | null> {
    this.renewing ??= this.lock(() => this.trade()).finally(() => (this.renewing = null));
    return this.renewing;
  }

  private async trade(attempt = 1): Promise<string | null> {
    // Read inside the lock: another tab may have traded the one that was here.
    const saved = this.store.read();
    if (saved?.userName !== this.currentUser()?.userName || !saved) {
      this.followOtherTabs();
      return null;
    }

    try {
      const tokens = await this.call<TokenResponse>('/api/auth/refresh', {
        refreshToken: saved.refreshToken,
      });
      this.accept(tokens);
      return tokens.accessToken;
    } catch (error) {
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      if (status === 409 && attempt < CONFLICT_RETRIES) {
        await new Promise((resolve) => setTimeout(resolve, CONFLICT_PAUSE_MS));
        return this.trade(attempt + 1);
      }
      if (status === 400 || status === 401) {
        this.store.clear();
        this.leave();
        return null;
      }
      // The Api is out of reach, which says nothing about the session.
      throw error;
    }
  }

  private accept(tokens: TokenResponse): void {
    this.store.write(tokens);
    this.access = {
      token: tokens.accessToken,
      renewAt: Date.now() + lifetimeOf(tokens.accessToken) - MARGIN_MS,
    };
    this.currentUser.set({ userName: tokens.userName, role: tokens.role });
  }

  private followOtherTabs(): void {
    const saved = this.store.read();
    if (!saved) {
      if (this.currentUser()) {
        this.goTo('/entrar');
      }
    } else if (saved.userName !== this.currentUser()?.userName) {
      this.goTo('/');
    } else if (saved.role !== this.currentUser()?.role) {
      this.currentUser.set({ userName: saved.userName, role: saved.role });
    }
  }

  private leave(): void {
    const query = new URLSearchParams({ sessao: 'encerrada', voltar: this.location.path() || '/' });
    this.goTo(`/entrar?${query}`);
  }

  private goTo(url: string): void {
    this.isLeaving = true;
    this.loadPage(url);
  }

  private call<T>(url: string, body: unknown, token?: string): Promise<T> {
    return firstValueFrom(
      this.http
        .post<T>(url, body, {
          context: new HttpContext().set(WITHOUT_SESSION, true),
          headers: token ? { Authorization: `Bearer ${token}` } : {},
        })
        .pipe(timeout(this.callLimit)),
    );
  }
}

/** From the token itself and not from its dates, because the clock of the computer may be wrong. */
function lifetimeOf(accessToken: string): number {
  const payload = accessToken.split('.')[1].replaceAll('-', '+').replaceAll('_', '/');
  const { iat, exp } = JSON.parse(atob(payload)) as { iat: number; exp: number };
  return (exp - iat) * 1000;
}
