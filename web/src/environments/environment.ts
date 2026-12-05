import { Environment } from './environment-type';

/** Production. The development build replaces this file with environment.development.ts. */
export const environment: Environment = {
  testUsers: [],
  testPassword: '',
  apiUrl: '',
  sleeps: false,
};
