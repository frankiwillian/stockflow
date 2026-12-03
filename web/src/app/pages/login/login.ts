import { Component, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatCard, MatCardContent } from '@angular/material/card';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { messageOf } from '../../api-error';
import { Session } from '../../auth/session';

@Component({
  selector: 'app-login',
  imports: [
    MatButton,
    MatCard,
    MatCardContent,
    MatError,
    MatFormField,
    MatInput,
    MatLabel,
    ReactiveFormsModule,
  ],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  /** Query parameters: where the person was going, and why they are here. */
  readonly voltar = input<string>();
  readonly sessao = input<string>();

  protected readonly testUsers = environment.testUsers;
  protected readonly isSending = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    userName: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/\S/)],
    }),
    password: new FormControl('', { nonNullable: true, validators: Validators.required }),
  });

  protected fill(userName: string): void {
    this.form.setValue({ userName, password: environment.testPassword });
  }

  protected async enter(): Promise<void> {
    if (this.form.invalid || this.isSending()) {
      return;
    }

    this.isSending.set(true);
    this.error.set('');
    const { userName, password } = this.form.getRawValue();
    try {
      await this.session.login(userName, password);
    } catch (error) {
      this.error.set(messageOf(error));
      return;
    } finally {
      this.isSending.set(false);
    }

    // The router only opens pages of this site.
    await this.router.navigateByUrl(this.voltar() ?? '/');
  }
}
