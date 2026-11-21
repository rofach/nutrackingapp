import { DecimalPipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { Product } from '../product.model';

@Component({
  imports: [DecimalPipe, MatIconModule],
  selector: 'app-product-card',
  styleUrl: './product-card.scss',
  templateUrl: './product-card.html',
})
export class ProductCard {
  readonly product = input.required<Product>();
  readonly selected = input<boolean>(false);
  readonly selectProduct = output<Product>();

  protected readonly categoryIcon = computed(() => {
    const category = this.product().category.toLowerCase();
    if (category.includes('meat') || category.includes('poultry') || category.includes('м')) {
      return 'set_meal';
    }
    if (category.includes('dairy') || category.includes('молоч')) {
      return 'egg_alt';
    }
    if (category.includes('grain') || category.includes('круп') || category.includes('злак')) {
      return 'bakery_dining';
    }
    if (category.includes('fruit') || category.includes('veg') || category.includes('овоч') || category.includes('фрукт')) {
      return 'eco';
    }
    return 'restaurant';
  });

  protected onSelect(): void {
    this.selectProduct.emit(this.product());
  }
}
