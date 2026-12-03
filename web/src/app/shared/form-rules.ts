import { AbstractControl, ValidatorFn } from '@angular/forms';

/** The largest integer of the Api. */
const MAX_INTEGER = 2_147_483_647;

/** Every rule leaves its text in the same place, so the fields show it the same way. */
export function refuse(message: string) {
  return { message };
}

export function text(options: { required?: string; max: number }): ValidatorFn {
  return ({ value }: AbstractControl<string>) => {
    const length = value.trim().length;
    if (!length && options.required) {
      return refuse(options.required);
    }
    return length > options.max ? refuse(`Use até ${options.max} caracteres.`) : null;
  };
}

export function sku({ value }: AbstractControl<string>) {
  const code = value.trim();
  return code.length >= 3 && code.length <= 20 && /^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$/.test(code)
    ? null
    : refuse('De 3 a 20 letras sem acento, números e hífens simples, como PAR-M8-50.');
}

/** A whole number from 1. */
export function positiveInteger({ value }: AbstractControl<string>) {
  const number = readInteger(value);
  return number !== null && number >= 1
    ? null
    : refuse('Informe um número inteiro a partir de 1, sem ponto, como 1000.');
}

/** A number such as 1250,50. */
export function decimal(options: { optional?: boolean; zero?: boolean }): ValidatorFn {
  return ({ value }: AbstractControl<string>) => {
    if (!value.trim() && options.optional) {
      return null;
    }
    const number = readDecimal(value);
    if (/^\d{12}/.test(value.trim())) {
      return refuse('Use até 11 algarismos antes da vírgula.');
    }
    if (number === null) {
      return refuse('Use só números, com vírgula e até 4 casas, como 1250,50.');
    }
    return number > 0 || options.zero ? null : refuse('Informe um valor maior que zero.');
  };
}

export function readInteger(value: string): number | null {
  // The phone and some programs write the minus sign in another way.
  const typed = value.trim().replace('−', '-');
  const number = /^[+-]?\d+$/.test(typed) ? Number(typed) : NaN;
  return Math.abs(number) <= MAX_INTEGER ? number : null;
}

/**
 * Only the comma separates the decimals: a dot could be 1.250 (a thousand) or 1.25, and a wrong guess would be a
 * wrong cost. With 15 digits, the number keeps its exact value here.
 */
export function readDecimal(value: string): number | null {
  const typed = value.trim();
  return /^\d{1,11}(,\d{1,4})?$/.test(typed) ? Number(typed.replace(',', '.')) : null;
}

export function writeDecimal(value: number | null): string {
  return value === null ? '' : String(value).replace('.', ',');
}
