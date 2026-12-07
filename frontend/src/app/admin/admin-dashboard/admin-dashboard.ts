import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { UserRole } from '../../core/models/auth.models';
import { AuthService } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { AdminOverviewDto, AdminUserSummaryDto } from '../admin.models';
import { AdminService } from '../admin.service';

@Component({
  selector: 'app-admin-dashboard',
  imports: [DatePipe, DecimalPipe, FormsModule, MatIconModule],
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.scss',
})
export class AdminDashboard implements OnInit {
  private readonly adminService = inject(AdminService);
  private readonly authService = inject(AuthService);
  private readonly notificationService = inject(NotificationService);

  protected readonly currentUserId = computed(() => this.authService.currentUser()?.id ?? '');

  protected readonly overview = signal<AdminOverviewDto | null>(null);
  protected readonly users = signal<AdminUserSummaryDto[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = 20;
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(0);

  protected readonly searchTerm = signal('');
  protected readonly selectedRole = signal<UserRole | ''>('');

  protected readonly isLoadingOverview = signal(false);
  protected readonly isLoadingUsers = signal(false);
  protected readonly busyUserId = signal<string | null>(null);
  protected readonly userPendingDelete = signal<AdminUserSummaryDto | null>(null);

  protected readonly availableRoles: readonly UserRole[] = ['User', 'Moderator', 'Admin'];

  private searchDebounceHandle: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.refreshAll();
  }

  protected refreshAll(): void {
    this.loadOverview();
    this.loadUsers();
  }

  protected onSearchChange(value: string): void {
    this.searchTerm.set(value);
    if (this.searchDebounceHandle) {
      clearTimeout(this.searchDebounceHandle);
    }
    this.searchDebounceHandle = setTimeout(() => {
      this.page.set(1);
      this.loadUsers();
    }, 300);
  }

  protected onRoleFilterChange(value: UserRole | ''): void {
    this.selectedRole.set(value);
    this.page.set(1);
    this.loadUsers();
  }

  protected goToPage(nextPage: number): void {
    if (nextPage < 1 || (this.totalPages() > 0 && nextPage > this.totalPages())) {
      return;
    }
    this.page.set(nextPage);
    this.loadUsers();
  }

  protected isSelf(user: AdminUserSummaryDto): boolean {
    return user.userId === this.currentUserId();
  }

  protected onRoleChange(user: AdminUserSummaryDto, newRole: UserRole): void {
    if (newRole === user.role || this.isSelf(user)) {
      return;
    }

    this.busyUserId.set(user.userId);
    this.adminService.updateUserRole(user.userId, newRole).subscribe({
      next: (updated) => {
        this.users.update((list) =>
          list.map((item) => (item.userId === updated.userId ? updated : item)),
        );
        this.busyUserId.set(null);
        this.notificationService.showSuccess(`Роль користувача ${updated.email} змінено на ${updated.role}.`);
        this.loadOverview();
      },
      error: () => {
        this.busyUserId.set(null);
        this.loadUsers();
      },
    });
  }

  protected openDeleteModal(user: AdminUserSummaryDto): void {
    if (this.isSelf(user)) {
      return;
    }
    this.userPendingDelete.set(user);
  }

  protected closeDeleteModal(): void {
    this.userPendingDelete.set(null);
  }

  protected confirmDelete(): void {
    const target = this.userPendingDelete();
    if (!target) {
      return;
    }

    this.busyUserId.set(target.userId);
    this.adminService.deleteUser(target.userId).subscribe({
      next: () => {
        this.busyUserId.set(null);
        this.userPendingDelete.set(null);
        this.notificationService.showSuccess(`Користувача ${target.email} видалено.`);
        this.refreshAll();
      },
      error: () => {
        this.busyUserId.set(null);
        this.userPendingDelete.set(null);
      },
    });
  }

  private loadOverview(): void {
    this.isLoadingOverview.set(true);
    this.adminService.getOverview().subscribe({
      next: (data) => {
        this.overview.set(data);
        this.isLoadingOverview.set(false);
      },
      error: () => {
        this.isLoadingOverview.set(false);
      },
    });
  }

  private loadUsers(): void {
    this.isLoadingUsers.set(true);
    this.adminService
      .getUsers({
        search: this.searchTerm(),
        role: this.selectedRole(),
        page: this.page(),
        pageSize: this.pageSize,
      })
      .subscribe({
        next: (response) => {
          this.users.set(response.items);
          this.totalCount.set(response.totalCount);
          this.totalPages.set(response.totalPages);
          this.isLoadingUsers.set(false);
        },
        error: () => {
          this.isLoadingUsers.set(false);
        },
      });
  }
}
