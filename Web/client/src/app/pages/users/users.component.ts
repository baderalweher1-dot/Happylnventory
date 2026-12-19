import { Component, OnDestroy, OnInit } from '@angular/core';
import { AuthService } from '../../_guards/auth.service';
import { UsersService } from './users.service';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { CreateUserComponent } from './create-user/create-user.component';
import { ChangepassComponent } from './change-pass/change-pass.component';
declare var $: any;

@Component({
  selector: 'app-users',
  templateUrl: './users.component.html',
  styleUrls: [
    "./users.component.scss"
  ]
})
export class UsersComponent implements OnInit, OnDestroy {
  dataOfTable = {
    Data: [] as any[],
    PageSize: 2,
    PageIndex: 0,
    keyword: '',
    DataCount: 0
  };
  currentUserRole: string;
  pagesArray: number[] = [];
  loading = false;
  /** Mirrors Entity.SystemUsers.DefaultAdminEmail on the backend. */
  private readonly defaultAdminEmail = 'admin@happywarehouse.com';
  constructor(public authService: AuthService,
    public usersService: UsersService, public dialog: MatDialog) {
      debugger;
          this.currentUserRole = authService.GetUserRole();

  }
  ngOnInit(): void {
    this.loadUsers();
  }
  onSearch() {
    this.dataOfTable.PageIndex = 0;
    this.loadUsers();
  }
  loadUsers() {
    const filter = {
      keyword: this.dataOfTable.keyword,
      pageIndex: this.dataOfTable.PageIndex,
      pageSize: this.dataOfTable.PageSize
    };
    this.loading = true;
    this.usersService.GetAllUsers(filter).then((response: any) => {
      this.loading = false;
      this.dataOfTable.Data = response.data;
      this.dataOfTable.DataCount = response.count;
      const pageCount = Math.ceil(this.dataOfTable.DataCount / this.dataOfTable.PageSize);
      this.pagesArray = Array(pageCount).fill(0);
    }).catch(error => {
      this.loading = false;
      console.error('Error:', error);
    });
  }
  changePage(newPageIndex: number) {
    if (newPageIndex < 0 || newPageIndex >= this.pagesArray.length) return;
    this.dataOfTable.PageIndex = newPageIndex;
    this.loadUsers();
  }
  onOpenCreateUserModal() {
    let dialogRef: MatDialogRef<any> = this.dialog.open(CreateUserComponent, {
      disableClose: false,
      width: '80vw',
      height: '80vh',
      data: {}
    });
    dialogRef.afterClosed().subscribe((result) => {
      window.location.reload();
    });
  }
  onEditUser(user: any) {
    let dialogRef: MatDialogRef<any> = this.dialog.open(CreateUserComponent, {
      disableClose: false,
      width: '80vw',
      height: '80vh',
      data: { rowId: user.id }
    });
    dialogRef.afterClosed().subscribe((result) => {
      if (result === true) {
        console.log("User created or updated, reloading users...");
        window.location.reload();
      } else {
        console.log("Dialog closed without saving.");
      }
    });
  }
  ChangePassword(user: any) {
    let dialogRef: MatDialogRef<any> = this.dialog.open(ChangepassComponent, {
      disableClose: false,
  width: 'auto',
  height: 'auto',
      data: { rowId: user.id }
    });
    dialogRef.afterClosed().subscribe((result) => {
      if (result === true) {
        console.log("User created or updated, reloading users...");
        window.location.reload();
      } else {
        console.log("Dialog closed without saving.");
      }
    });
  }
  /**
   * True only for the built-in administrator, never for every Admin-role user.
   * The backend enforces the same rule; this only hides the control.
   */
  isDefaultAdmin(user: any): boolean {
    return (user?.email || '').toLowerCase() === this.defaultAdminEmail;
  }

  onDeleteUser(user: any) {
    if (confirm(`Are you sure you want to delete user ${user.fullName}?`)) {
      this.usersService.RemoveUser(user.id).then((res: any) => {
        if (res && res.isSuccessfull) {
          this.loadUsers();
          return;
        }
        // Backend rejected it (e.g. the default admin). Surface its reason.
        const reason = res && res.errors && res.errors.length
          ? res.errors[0]
          : 'Failed to delete user.';
        alert(reason);
      }).catch((err) => {
        console.error('Failed to delete user', err);
        alert('Failed to delete user.');
      });
    }
  }

  ngOnDestroy(): void {
  }
}

