import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

/** Keeps the place of a screen of the next stories. */
@Component({
  selector: 'app-coming-soon',
  template: `
    <h1>{{ data['title'] }}</h1>
    <p>Esta tela ainda está em construção. Por enquanto, use o Swagger da Api.</p>
  `,
})
export class ComingSoon {
  protected readonly data = inject(ActivatedRoute).snapshot.data;
}
