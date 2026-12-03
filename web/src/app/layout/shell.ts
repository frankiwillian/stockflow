import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButton, MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatListItem, MatListItemIcon, MatNavList } from '@angular/material/list';
import { MatSidenav, MatSidenavContainer, MatSidenavContent } from '@angular/material/sidenav';
import { MatToolbar } from '@angular/material/toolbar';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { distinctUntilChanged, filter, map } from 'rxjs';
import { ROLE_NAMES, areasOf } from '../areas';
import { Session } from '../auth/session';

const SMALL_SCREEN = '(max-width: 839px)';

/** The bar, the menu of the role and the place of the pages. */
@Component({
  selector: 'app-shell',
  imports: [
    MatButton,
    MatIcon,
    MatIconButton,
    MatListItem,
    MatListItemIcon,
    MatNavList,
    MatSidenav,
    MatSidenavContainer,
    MatSidenavContent,
    MatToolbar,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly session = inject(Session);
  private readonly breakpoints = inject(BreakpointObserver);

  protected readonly user = this.session.user;
  protected readonly roleName = computed(() => ROLE_NAMES[this.user()?.role ?? 'Operator']);
  protected readonly areas = computed(() => {
    const user = this.user();
    return user ? areasOf(user.role) : [];
  });
  protected readonly isSmall = toSignal(
    this.breakpoints.observe(SMALL_SCREEN).pipe(map((state) => state.matches)),
    { initialValue: this.breakpoints.isMatched(SMALL_SCREEN) },
  );
  protected readonly isLeaving = signal(false);

  private readonly content = viewChild(MatSidenavContent);

  constructor() {
    // Another page starts at its top. The pages of a list are the same page, with other parameters.
    inject(Router)
      .events.pipe(
        filter((event) => event instanceof NavigationEnd),
        map((event) => event.urlAfterRedirects.split('?')[0]),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        const content = this.content();
        if (content) {
          content.getElementRef().nativeElement.scrollTop = 0;
        }
      });
  }

  protected async logout(): Promise<void> {
    if (this.isLeaving()) {
      return;
    }
    this.isLeaving.set(true);
    await this.session.logout();
  }
}
