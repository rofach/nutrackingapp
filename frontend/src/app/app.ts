import { NgOptimizedImage } from '@angular/common';
import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

interface NavItem {
  label: string;
  route: string | null;
}

@Component({
  imports: [NgOptimizedImage, RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly navItems: readonly NavItem[] = [
    { label: 'Каталог продуктів', route: '/products' },
    { label: 'Дашборд', route: null },
    { label: 'Щоденник харчування', route: null },
    { label: 'Аналітика та звіти', route: null },
    { label: 'Профіль', route: null },
  ];
}
