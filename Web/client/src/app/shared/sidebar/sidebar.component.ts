import { Component, HostBinding, HostListener, OnDestroy } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { filter } from 'rxjs/operators';
import { AuthService } from '../../_guards/auth.service';
import { LayoutService } from '../layout.service';

@Component({
  selector: 'app-sidebar',
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.css'
})
export class SidebarComponent implements OnDestroy {
  /** Desktop icon-only rail. */
  @HostBinding('class.collapsed') collapsed = false;

  /** Mobile drawer visibility. */
  @HostBinding('class.open') drawerOpen = false;

  /** Mirrors the existing Home-card rule: the Logs entry is Admin-only. */
  isAdmin = false;

  private readonly subscriptions = new Subscription();

  constructor(
    private layoutService: LayoutService,
    private authService: AuthService,
    private router: Router
  ) {
    // GetUserRole() decodes the JWT and throws when the token is missing or
    // malformed. The sidebar renders on every authenticated route, so a throw
    // here would take down the whole shell -- fall back to hiding Logs instead.
    try {
      this.isAdmin = this.authService.GetUserRole() === 'Admin';
    } catch {
      this.isAdmin = false;
    }

    this.subscriptions.add(
      this.layoutService.collapsed$.subscribe(value => (this.collapsed = value))
    );
    this.subscriptions.add(
      this.layoutService.drawerOpen$.subscribe(value => (this.drawerOpen = value))
    );
    this.subscriptions.add(
      this.router.events
        .pipe(filter(event => event instanceof NavigationEnd))
        .subscribe(() => this.layoutService.closeDrawer())
    );
  }

  onBackdropClick(): void {
    this.layoutService.closeDrawer();
  }

  /**
   * NavigationEnd covers normal navigation; this also closes the drawer when
   * the already-active item is tapped, which the router ignores.
   */
  onNavigate(): void {
    this.layoutService.closeDrawer();
  }

  /** Avoid leaving the body scroll-locked if the viewport grows while open. */
  @HostListener('window:resize')
  onWindowResize(): void {
    if (this.drawerOpen && this.layoutService.isDesktop) {
      this.layoutService.closeDrawer();
    }
  }

  ngOnDestroy(): void {
    this.subscriptions.unsubscribe();
  }
}
