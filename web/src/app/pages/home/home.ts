import { Component, computed, inject } from '@angular/core';
import { MatCard, MatCardContent } from '@angular/material/card';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ROLE_NAMES, areasOf } from '../../areas';
import { Session } from '../../auth/session';

@Component({
  selector: 'app-home',
  imports: [MatCard, MatCardContent, MatIcon, RouterLink],
  templateUrl: './home.html',
  styleUrl: './home.scss',
})
export class Home {
  protected readonly user = inject(Session).user;
  protected readonly roleName = computed(() => ROLE_NAMES[this.user()?.role ?? 'Operator']);
  protected readonly areas = computed(() => {
    const user = this.user();
    return user ? areasOf(user.role) : [];
  });
}
