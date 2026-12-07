import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from './core/services/auth.service';
import { LoadingService } from './core/services/loading.service';
import { NotificationService } from './core/services/notification.service';
import { ProfileService } from './core/services/profile.service';

interface NavItem {
  label: string;
  shortLabel: string;
  icon: string;
  route: string;
}

@Component({
  imports: [
    MatIconModule,
    MatProgressBarModule,
    NgOptimizedImage,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly authService = inject(AuthService);
  protected readonly loadingService = inject(LoadingService);
  protected readonly notificationService = inject(NotificationService);
  private readonly profileService = inject(ProfileService);
  private readonly router = inject(Router);

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly showAppShell = computed(
    () => this.authService.isAuthenticated() && !this.currentUrl().startsWith('/onboarding'),
  );

  protected readonly userDisplayName = computed(() => {
    const profileName = this.profileService.profile()?.displayName?.trim();
    if (profileName) {
      return profileName;
    }
    const user = this.authService.currentUser();
    if (!user) {
      return '';
    }
    return user.displayName?.trim() || user.email;
  });

  protected readonly userSubtitle = computed(() => {
    const user = this.authService.currentUser();
    if (!user) {
      return '';
    }
    return user.displayName?.trim() ? user.email : user.role;
  });

  private readonly baseNavItems: readonly NavItem[] = [
    { label: 'Каталог продуктів', shortLabel: 'Каталог', icon: 'restaurant_menu', route: '/products' },
    { label: 'Щоденник харчування', shortLabel: 'Щоденник', icon: 'menu_book', route: '/diary' },
    { label: 'Калькулятор', shortLabel: 'Калькулятор', icon: 'calculate', route: '/calculator' },
    { label: 'Вода', shortLabel: 'Вода', icon: 'water_drop', route: '/water' },
    { label: 'Аналітика', shortLabel: 'Аналітика', icon: 'monitoring', route: '/analytics' },
    { label: 'ШІ-асистент', shortLabel: 'ШІ-чат', icon: 'smart_toy', route: '/assistant' },
    { label: 'Профіль', shortLabel: 'Профіль', icon: 'person', route: '/profile' },
  ];

  protected readonly navItems = computed<readonly NavItem[]>(() =>
    this.authService.isAdmin()
      ? [
          ...this.baseNavItems,
          { label: 'Адмінка', shortLabel: 'Адмін', icon: 'admin_panel_settings', route: '/admin' },
        ]
      : this.baseNavItems,
  );

  protected onLogout(): void {
    this.notificationService.clear();
    this.profileService.clearProfile();
    this.authService.logout();
  }
}
