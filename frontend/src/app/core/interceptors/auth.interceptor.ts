import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';

const ANONYMOUS_AUTH_PATHS = [
  '/api/v1/auth/login',
  '/api/v1/auth/register',
  '/api/v1/auth/google',
];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const isAnonymousAuthRequest = ANONYMOUS_AUTH_PATHS.some((path) => req.url.includes(path));
  if (isAnonymousAuthRequest || req.headers.has('Authorization')) {
    return next(req);
  }

  const authService = inject(AuthService);
  const token = authService.getValidToken();
  if (!token) {
    return next(req);
  }

  const authenticatedReq = req.clone({
    setHeaders: {
      Authorization: `Bearer ${token}`,
    },
  });

  return next(authenticatedReq);
};
