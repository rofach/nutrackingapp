export type UserRole = 'User' | 'Moderator' | 'Admin';

export interface RegisterRequestDto {
  email: string;
  password: string;
  displayName?: string | null;
}

export interface LoginRequestDto {
  email: string;
  password: string;
}

export interface GoogleLoginRequestDto {
  idToken: string;
}

export interface AuthUserDto {
  id: string;
  email: string;
  displayName: string | null;
  role: UserRole;
}

export interface AuthResponseDto {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUserDto;
}

export interface ApiErrorDto {
  code: string;
  message: string;
}
