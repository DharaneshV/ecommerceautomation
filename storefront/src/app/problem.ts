import { HttpErrorResponse } from '@angular/common/http';

export function problemMessage(error: HttpErrorResponse, fallback: string): string {
  if (error.status >= 500) {
    const reference = error.error?.requestId;
    return typeof reference === 'string' ? fallback + ' Reference: ' + reference : fallback;
  }
  if (typeof error.error?.detail === 'string') return error.error.detail;
  return typeof error.error === 'string' ? error.error : fallback;
}
