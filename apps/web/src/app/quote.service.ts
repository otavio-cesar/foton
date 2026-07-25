import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { from, Observable, switchMap } from 'rxjs';
import { QuoteRequest } from './quote-request';

@Injectable({ providedIn: 'root' })
export class QuoteService {
  private readonly endpoint = '/api/quotes';

  constructor(private readonly http: HttpClient) {}

  createQuote(request: QuoteRequest): Observable<{ id: string; status: string }> {
    const body = JSON.stringify(request);
    const idempotencyKey = crypto.randomUUID();

    return from(this.sha256(body)).pipe(
      switchMap((contentSha256) =>
        this.http.post<{ id: string; status: string }>(this.endpoint, body, {
          headers: {
            'Content-Type': 'application/json',
            'Idempotency-Key': idempotencyKey,
            'x-amz-content-sha256': contentSha256
          }
        })
      )
    );
  }

  private async sha256(value: string): Promise<string> {
    const bytes = new TextEncoder().encode(value);
    const digest = await crypto.subtle.digest('SHA-256', bytes);

    return Array.from(new Uint8Array(digest))
      .map((byte) => byte.toString(16).padStart(2, '0'))
      .join('');
  }
}
