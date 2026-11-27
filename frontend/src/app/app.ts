import { NgOptimizedImage } from '@angular/common';
import { Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

interface NavItem {
  label: string;
  shortLabel: string;
  icon: string;
  route: string | null;
}

@Component({
  imports: [MatIconModule, NgOptimizedImage, RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly navItems: readonly NavItem[] = [
    { label: 'Каталог продуктів', shortLabel: 'Продукти', icon: 'restaurant_menu', route: '/products' },
    { label: 'Дашборд', shortLabel: 'Головна', icon: 'dashboard', route: null },
    { label: 'Щоденник харчування', shortLabel: 'Щоденник', icon: 'menu_book', route: null },
    { label: 'Аналітика та звіти', shortLabel: 'Аналітика', icon: 'bar_chart', route: null },
    { label: 'Профіль', shortLabel: 'Профіль', icon: 'person', route: null },
  ];
}
