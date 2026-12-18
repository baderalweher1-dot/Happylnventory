import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable } from 'rxjs';

/**
 * Single source of truth for the authenticated shell layout.
 *
 * Two independent flags:
 *  - collapsed : desktop (>= 992px) icon-only rail
 *  - drawerOpen: mobile  (<  992px) off-canvas drawer
 *
 * The navbar toggle and the sidebar are siblings, so they share state here
 * rather than through @Input/@Output.
 */
@Injectable({ providedIn: 'root' })
export class LayoutService {
  /** Matches the 992px breakpoint used in the sidebar stylesheet. */
  private static readonly DESKTOP_MIN_WIDTH = 992;

  private readonly collapsedSource = new BehaviorSubject<boolean>(false);
  private readonly drawerOpenSource = new BehaviorSubject<boolean>(false);

  readonly collapsed$: Observable<boolean> = this.collapsedSource.asObservable();
  readonly drawerOpen$: Observable<boolean> = this.drawerOpenSource.asObservable();

  get isDesktop(): boolean {
    return window.innerWidth >= LayoutService.DESKTOP_MIN_WIDTH;
  }

  /** Navbar hamburger: collapses the rail on desktop, opens the drawer on mobile. */
  toggle(): void {
    if (this.isDesktop) {
      this.collapsedSource.next(!this.collapsedSource.value);
    } else {
      this.setDrawerOpen(!this.drawerOpenSource.value);
    }
  }

  closeDrawer(): void {
    if (this.drawerOpenSource.value) {
      this.setDrawerOpen(false);
    }
  }

  private setDrawerOpen(open: boolean): void {
    this.drawerOpenSource.next(open);
    // Scroll lock applied inline so no global stylesheet is required.
    document.body.style.overflow = open ? 'hidden' : '';
  }
}
