import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { ApiErrorDto } from '../models/auth.models';
import { AuthService } from '../services/auth.service';
import { NotificationService } from '../services/notification.service';

export const SKIP_GLOBAL_ERROR_TOAST = new HttpContextToken<boolean>(() => false);

const ANONYMOUS_AUTH_PATHS = [
  '/api/v1/auth/login',
  '/api/v1/auth/register',
  '/api/v1/auth/google',
];

export function extractApiError(error: unknown): ApiErrorDto {
  if (!(error instanceof HttpErrorResponse)) {
    return {
      code: 'UnexpectedError',
      message: 'Сталася неочікувана помилка. Спробуйте ще раз.',
    };
  }

  const body = error.error;
  if (isApiErrorBody(body)) {
    return {
      code: body.code,
      message: body.message,
    };
  }

  const problemMessage = extractProblemDetailsMessage(body);
  if (problemMessage) {
    return {
      code: `HTTP_${error.status}`,
      message: problemMessage,
    };
  }

  switch (error.status) {
    case 0:
      return {
        code: 'NetworkError',
        message: 'Не вдалося з’єднатися із сервером. Перевірте підключення або запущений API.',
      };
    case 400:
      return {
        code: 'BadRequest',
        message: 'Некоректні дані запиту. Перевірте введені поля.',
      };
    case 401:
      return {
        code: 'Unauthorized',
        message: 'Потрібна авторизація або сесія завершилася.',
      };
    case 403:
      return {
        code: 'Forbidden',
        message: 'У вас недостатньо прав для виконання цієї дії.',
      };
    case 404:
      return {
        code: 'NotFound',
        message: 'Запитаний ресурс не знайдено.',
      };
    case 409:
      return {
        code: 'Conflict',
        message: 'Конфлікт даних. Запис уже існує.',
      };
    default:
      return {
        code: error.status >= 500 ? 'ServerError' : `HTTP_${error.status}`,
        message:
          error.status >= 500
            ? 'Внутрішня помилка сервера. Спробуйте пізніше.'
            : 'Не вдалося виконати запит. Спробуйте ще раз.',
      };
  }
}

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const authService = inject(AuthService);
  const notificationService = inject(NotificationService);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const apiError = extractApiError(error);
        const isAnonymousAuthRequest = ANONYMOUS_AUTH_PATHS.some((path) => req.url.includes(path));
        const skipGlobalToast = req.context.get(SKIP_GLOBAL_ERROR_TOAST);

        if (error.status === 401 && !isAnonymousAuthRequest) {
          authService.clearSession();
          notificationService.showError(
            'Сесія завершилася або токен недійсний. Увійдіть повторно.',
            apiError.code,
          );
          if (!router.url.startsWith('/auth/')) {
            void router.navigate(['/auth/login'], {
              queryParams: { returnUrl: router.url },
            });
          }
        } else if (
          !skipGlobalToast &&
          (!isAnonymousAuthRequest || error.status === 0 || error.status >= 500)
        ) {
          notificationService.showError(apiError.message, apiError.code);
        }
      }

      return throwError(() => error);
    }),
  );
};

function isApiErrorBody(body: unknown): body is ApiErrorDto {
  return (
    typeof body === 'object' &&
    body !== null &&
    'code' in body &&
    'message' in body &&
    typeof (body as { code: unknown }).code === 'string' &&
    typeof (body as { message: unknown }).message === 'string'
  );
}

function extractProblemDetailsMessage(body: unknown): string | null {
  if (typeof body !== 'object' || body === null) {
    return null;
  }

  const record = body as Record<string, unknown>;
  if (typeof record['errors'] === 'object' && record['errors'] !== null) {
    const errorsObj = record['errors'] as Record<string, unknown>;
    for (const value of Object.values(errorsObj)) {
      if (Array.isArray(value) && typeof value[0] === 'string') {
        return value[0];
      }
    }
  }

  if (typeof record['detail'] === 'string' && record['detail'].trim().length > 0) {
    return record['detail'];
  }

  if (typeof record['title'] === 'string' && record['title'].trim().length > 0) {
    return record['title'];
  }

  return null;
}
