import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { jwtDecode, JwtPayload } from 'jwt-decode';


@Injectable()
export class AuthService {
  userToken: any = localStorage.getItem('token');
  decodedToken: any;
  constructor(private http: HttpClient,private router: Router, ) {
  }
  login(model: any) {
    return new Promise((resolve, reject) => {
      this.http.post('Auth/login', model)
        .subscribe({
          next: (response: any) => {
            const user = response;
            if (user && user.accessToken) {
              localStorage.setItem('token', user.accessToken);
              resolve({ success: true });
            } else {
              resolve({ success: false });
            }
          },
          // 403 + { reason: 'AccountDisabled' } means the credentials were
          // correct but the account is switched off.
          error: (err: any) => {
            const reason = err && err.status === 403 && err.error
              ? err.error.reason
              : null;
            resolve({ success: false, reason: reason });
          }
        });
    });
  }
  GetUserRole(): string {
    const userToken:any = localStorage.getItem('token');
    this.decodedToken = jwtDecode<JwtPayload>(userToken);
    return this.decodedToken.role
  }
    logout() {
    localStorage.clear();
     this.router.navigateByUrl('/login');
   }
}
