import { Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';

/** A page that only explains something and offers the way back. */
@Component({
  selector: 'app-notice',
  imports: [MatButton, RouterLink],
  template: `
    <h1>{{ data['title'] }}</h1>
    <p>{{ data['text'] }}</p>
    <a matButton="filled" routerLink="/">Voltar ao início</a>
  `,
})
export class Notice {
  protected readonly data = inject(ActivatedRoute).snapshot.data;
}
