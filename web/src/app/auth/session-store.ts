import { Injectable } from '@angular/core';

export type Role = 'Operator' | 'Buyer' | 'Manager';

export interface User {
  userName: string;
  role: Role;
}

export interface SavedSession extends User {
  refreshToken: string;
}

export const SESSION_KEY = 'stockflow.session';

/** What survives a reload and is shared by the tabs (ADR 0013). The access token is never here. */
@Injectable({ providedIn: 'root' })
export class SessionStore {
  read(): SavedSession | null {
    try {
      const saved = JSON.parse(localStorage.getItem(SESSION_KEY) ?? 'null') as SavedSession | null;
      return saved?.refreshToken && saved.userName && saved.role ? saved : null;
    } catch {
      return null;
    }
  }

  write({ refreshToken, userName, role }: SavedSession): void {
    localStorage.setItem(SESSION_KEY, JSON.stringify({ refreshToken, userName, role }));
  }

  clear(): void {
    localStorage.removeItem(SESSION_KEY);
  }
}
