import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { WakeUp } from './wake-up';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `
    <router-outlet />
    <!-- Always on the page, so a screen reader announces what appears in it. -->
    <div class="wake-up" role="status">
      @if (wakeUp.isWaking()) {
        <p>
          A demonstração estava dormindo para não gastar a cota gratuita e está acordando. A
          primeira resposta pode levar até um minuto.
        </p>
      }
    </div>
  `,
  styles: `
    .wake-up p {
      position: fixed;
      inset: auto 16px 16px;
      z-index: 1000;
      max-width: 640px;
      margin: 0 auto;
      padding: 12px 16px;
      border-radius: 8px;
      background: var(--mat-sys-inverse-surface);
      color: var(--mat-sys-inverse-on-surface);
      font: var(--mat-sys-body-medium);
    }
  `,
})
export class App {
  protected readonly wakeUp = inject(WakeUp);
}
