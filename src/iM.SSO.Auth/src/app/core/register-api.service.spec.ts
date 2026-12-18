import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RegisterApiService, RegisterResponse } from './register-api.service';

describe('RegisterApiService', () => {
  let service: RegisterApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(RegisterApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('posts exactly the four fields to /api/end-users/register', () => {
    const body = {
      userName: 'pat',
      email: 'pat@example.com',
      password: 'password1',
      displayName: 'Pat',
    };
    const created: RegisterResponse = {
      id: '11111111-1111-1111-1111-111111111111',
      userName: 'pat',
      email: 'pat@example.com',
      displayName: 'Pat',
    };
    let result: RegisterResponse | undefined;

    service.register(body).subscribe((response) => (result = response));

    const request = http.expectOne('/api/end-users/register');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush(created, { status: 201, statusText: 'Created' });

    expect(result).toEqual(created);
  });
});
