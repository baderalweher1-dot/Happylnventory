import { Component } from '@angular/core';
import { NgForm } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../_guards/auth.service';
@Component({
  selector: 'app-login',
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss']
})
export class LoginComponent {
  constructor(private router: Router, private authService: AuthService,) {}
  public model: any = {
    password: '',
    email: ''
  };
  isValidFormSubmitted = false;
  /** Shown inline on the login panel; not used for invalid credentials. */
  errorMessage = '';
  onLogin(form: NgForm) {
    this.isValidFormSubmitted = true;
    if (form.invalid) {
      this.isValidFormSubmitted = false;
      return;
    }
    this.errorMessage = '';
    this.authService.login(this.model).then(((result: any) => {
      if (result && result.success) {
        alert("You have successfully logged in.");
        this.router.navigateByUrl('/pages/dashboard');
      } else if (result && result.reason === 'AccountDisabled') {
        this.errorMessage = 'This account has been disabled. Please contact support.';
        localStorage.clear();
      } else {
        alert("Login error");
        localStorage.clear();
      }
    }));
  }
}
