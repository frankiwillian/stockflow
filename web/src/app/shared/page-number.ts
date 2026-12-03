/** The last page that the Api accepts. */
const MAX_PAGE = 21_474_836;

/** The page in the address, which anybody can type. */
export function pageNumber(value: unknown): number {
  const page = Number(value);
  return Number.isInteger(page) && page >= 1 && page <= MAX_PAGE ? page : 1;
}
