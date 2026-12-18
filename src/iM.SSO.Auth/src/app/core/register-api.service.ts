import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface RegisterRequest {
  userName: string;
  email: string;
  password: string;
  displayName: string;
}

export interface RegisterResponse {
  id: string;
  userName: string;
  email: string;
  displayName: string;
}

@Injectable({ providedIn: 'root' })
export class RegisterApiService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl.replace(/\/+$/, '')}/end-users/register`;

  register(request: RegisterRequest): Observable<RegisterResponse> {
    return this.http.post<RegisterResponse>(this.url, request);
  }
}
