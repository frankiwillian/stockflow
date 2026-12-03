import { FormControl } from '@angular/forms';
import {
  decimal,
  positiveInteger,
  readDecimal,
  readInteger,
  sku,
  writeDecimal,
} from './form-rules';
import { pageNumber } from './page-number';

const isRight = (rule: (control: FormControl<string>) => object | null, value: string) =>
  rule(new FormControl(value, { nonNullable: true })) === null;

describe('form rules', () => {
  it.each([
    ['1250,50', 1250.5],
    [' 0,0001 ', 0.0001],
    ['99999999999,9999', 99999999999.9999],
    ['1.250', null], // a thousand or 1.25?
    ['1.25', null],
    ['1,23456', null],
    ['-1', null],
    ['1e3', null],
    ['', null],
  ])('reads the decimal %j as %j', (typed, number) => expect(readDecimal(typed)).toBe(number));

  it('writes the decimal as it is typed', () => {
    expect(writeDecimal(1250.5)).toBe('1250,5');
    expect(writeDecimal(0)).toBe('0');
    expect(writeDecimal(null)).toBe('');
  });

  it.each([
    ['5', 5],
    ['+5', 5],
    ['-3', -3],
    ['−3', -3],
    ['2147483648', null],
    ['1,5', null],
    ['', null],
  ])('reads the integer %j as %j', (typed, number) => expect(readInteger(typed)).toBe(number));

  it.each(['PAR-M8-50', ' par ', 'ABC', 'A'.repeat(20)])('accepts the SKU %j', (value) =>
    expect(isRight(sku, value)).toBe(true),
  );

  it.each(['', 'AB', 'A'.repeat(21), 'A--B', '-AB', 'AB-', 'AÇO', 'A B C'])(
    'refuses the SKU %j',
    (value) => expect(isRight(sku, value)).toBe(false),
  );

  it('knows when zero and nothing are good', () => {
    expect(isRight(decimal({}), '0')).toBe(false);
    expect(isRight(decimal({}), '')).toBe(false);
    expect(isRight(decimal({ zero: true, optional: true }), '0')).toBe(true);
    expect(isRight(decimal({ zero: true, optional: true }), '')).toBe(true);
    expect(isRight(positiveInteger, '0')).toBe(false);
  });

  it.each([
    ['3', 3],
    [undefined, 1],
    ['0', 1],
    ['-1', 1],
    ['1.5', 1],
    ['x', 1],
    ['99999999999', 1],
  ])('reads the page %j as %i', (typed, page) => expect(pageNumber(typed)).toBe(page));
});
