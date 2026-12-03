export interface Environment {
  /** Shown in the login screen. Only the development build has them. */
  testUsers: { userName: string; description: string }[];
  testPassword: string;
}
