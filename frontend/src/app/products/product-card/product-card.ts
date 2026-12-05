import { DecimalPipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { DIETARY_RESTRICTION_LABELS } from '../../core/models/profile.models';
import { EMPTY_PRODUCT_ID, Product } from '../product.model';

@Component({
  imports: [DecimalPipe, MatIconModule, MatProgressSpinnerModule],
  selector: 'app-product-card',
  styleUrl: './product-card.scss',
  templateUrl: './product-card.html',
})
export class ProductCard {
  readonly product = input.required<Product>();
  readonly selected = input<boolean>(false);
  readonly importing = input<boolean>(false);

  readonly selectProduct = output<Product>();
  readonly importProduct = output<Product>();
  readonly addToDiary = output<Product>();
  readonly viewDetails = output<Product>();

  protected readonly categoryIcon = computed(() => {
    const category = (this.product().category ?? '').toLowerCase();
    if (category.includes('meat') || category.includes('poultry') || category.includes('м')) {
      return 'set_meal';
    }
    if (category.includes('dairy') || category.includes('молоч')) {
      return 'egg_alt';
    }
    if (category.includes('grain') || category.includes('круп') || category.includes('злак')) {
      return 'bakery_dining';
    }
    if (
      category.includes('fruit') ||
      category.includes('veg') ||
      category.includes('овоч') ||
      category.includes('фрукт')
    ) {
      return 'eco';
    }
    return 'restaurant';
  });

  protected readonly externalSourceLabel = computed(() => {
    const source = this.product().source;
    if (!source || source === 'Local') {
      return null;
    }
    return source;
  });

  protected readonly canImport = computed(() => {
    const item = this.product();
    return item.id === EMPTY_PRODUCT_ID && Boolean(item.externalId);
  });

  protected readonly restrictionLabelsText = computed(() => {
    const item = this.product();
    if (!item.isRestricted) {
      return null;
    }

    const labels = (item.matchedRestrictions ?? [])
      .map((restriction) => DIETARY_RESTRICTION_LABELS[restriction] ?? restriction)
      .filter((label) => label.length > 0);

    return labels.length > 0 ? labels.join(', ') : 'Дієтичне обмеження';
  });

  protected onSelect(): void {
    this.selectProduct.emit(this.product());
  }

  protected onCardKeydown(event: KeyboardEvent): void {
    if (event.target !== event.currentTarget) {
      return;
    }
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.onSelect();
    }
  }

  protected onImport(event: Event): void {
    event.stopPropagation();
    if (this.importing()) {
      return;
    }
    this.importProduct.emit(this.product());
  }

  protected onAddToDiary(event: Event): void {
    event.stopPropagation();
    this.addToDiary.emit(this.product());
  }

  protected onViewDetails(event: Event): void {
    event.stopPropagation();
    this.viewDetails.emit(this.product());
  }
}
