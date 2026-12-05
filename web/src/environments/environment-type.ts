export interface Environment {
  /** Shown in the login screen. Only the development build and the demonstrations have them. */
  testUsers: { userName: string; description: string }[];
  testPassword: string;
  /** Where the Api is. Empty: the domain of the panel. */
  apiUrl: string;
  /** Whether the Api sleeps when nobody uses it, as in the public demonstration. */
  sleeps: boolean;
}
