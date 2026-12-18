import { Component } from '@angular/core';
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { AuthService } from '../../_guards/auth.service';
import { LayoutService } from '../layout.service';
@Component({
  selector: 'app-navbar',
  templateUrl: './navbar.component.html',
  styleUrl: './navbar.component.css'
})
export class NavbarComponent {

    constructor(private authService: AuthService,
    private router: Router,
    private layoutService: LayoutService
  ) {

    }
  public onLogout() {
    this.authService.logout();
  }

  /** Collapses the desktop rail or opens the mobile drawer. */
  public onToggleSidebar() {
    this.layoutService.toggle();
  }
}
