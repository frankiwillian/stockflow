import { Component, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

export interface Status {
  text: string;
  icon: string;
  tone: 'bad' | 'warn' | 'good' | 'quiet';
}

/** A status with icon and text, so nobody depends on the color. */
@Component({
  selector: 'app-status-tag',
  imports: [MatIcon],
  template: `
    <span class="status" [class]="of().tone">
      <mat-icon [svgIcon]="of().icon" aria-hidden="true" />
      {{ of().text }}
    </span>
  `,
  styles: `
    .status {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 10px 2px 6px;
      border-radius: 999px;
      font: var(--mat-sys-body-medium);
      font-weight: 600;
    }

    // On a phone, the text breaks instead of pushing the table out.
    @media (min-width: 600px) {
      .status {
        white-space: nowrap;
      }
    }

    mat-icon {
      flex: none;
      width: 18px;
      height: 18px;
    }

    .bad {
      background: #ffdad6;
      color: #8c0009;
    }

    .warn {
      background: #ffe9b8;
      color: #5f4100;
    }

    .good {
      background: #cdeedd;
      color: #0b4f3f;
    }

    .quiet {
      background: #e3e5e8;
      color: #3c4148;
    }
  `,
})
export class StatusTag {
  readonly of = input.required<Status>();
}
