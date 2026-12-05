import { Environment } from './environment-type';
import { environment as development } from './environment.development';

/**
 * The public demonstration (ADR 0015): the test users, an Api on another domain that sleeps when nobody uses it.
 * The deploy writes the address of the Api in place of the mark (scripts/point-to-api.mjs).
 */
export const environment: Environment = {
  ...development,
  apiUrl: '__STOCKFLOW_API_URL__',
  sleeps: true,
};
