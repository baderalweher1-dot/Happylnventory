// src/app/shared/shared.module.ts
import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { NavbarComponent } from './navbar/navbar.component';
import { SidebarComponent } from './sidebar/sidebar.component';

@NgModule({
  declarations: [NavbarComponent, SidebarComponent],
  imports: [CommonModule, RouterModule], // RouterModule: routerLink / routerLinkActive
  exports: [NavbarComponent, SidebarComponent] // ✅ تصديره ليستعمل في أي مكان
})
export class SharedModule {}
