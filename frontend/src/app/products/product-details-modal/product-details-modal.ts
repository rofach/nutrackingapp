import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import {
  DIETARY_RESTRICTION_LABELS,
  DietaryRestriction,
} from '../../core/models/profile.models';
import { EMPTY_PRODUCT_ID, Product, ProductSource } from '../product.model';

export interface ProductDetailsModalData {
  product: Product;
}

export type ProductDetailsModalAction = 'addToDiary' | 'import';

export interface ProductDetailsModalResult {
  action: ProductDetailsModalAction;
  product: Product;
}

interface RestrictionItem {
  value: DietaryRestriction;
  label: string;
  isMatched: boolean;
}

interface MicronutrientItem {
  label: string;
  value: number;
  unit: string;
}

const OFF_TAG_LABELS: Record<string, string> = {
  milk: 'Молоко',
  gluten: 'Глютен',
  eggs: 'Яйця',
  nuts: 'Горіхи',
  peanuts: 'Арахіс',
  soybeans: 'Соя',
  fish: 'Риба',
  crustaceans: 'Ракоподібні',
  molluscs: 'Молюски',
  'sesame-seeds': 'Кунжут',
  mustard: 'Гірчиця',
  celery: 'Селера',
  lupin: 'Люпин',
  'sulphur-dioxide-and-sulphites': 'Сульфіти',
  wheat: 'Пшениця',
  oats: 'Овес',
  barley: 'Ячмінь',
  rye: 'Жито',
  hazelnuts: 'Фундук',
  almonds: 'Мигдаль',
  walnuts: 'Волоські горіхи',
};

const SOURCE_LABELS: Record<ProductSource, string> = {
  Local: 'Локальна БД',
  OpenFoodFacts: 'OpenFoodFacts',
  Spoonacular: 'Spoonacular',
};

function formatTagLabel(rawTag: string): string {
  const cleaned = rawTag.trim().toLowerCase();
  const withoutPrefix = cleaned.includes(':')
    ? cleaned.slice(cleaned.indexOf(':') + 1)
    : cleaned;

  const known = OFF_TAG_LABELS[withoutPrefix];
  if (known) {
    return known;
  }

  const spaced = withoutPrefix.replace(/[-_]+/g, ' ').trim();
  if (!spaced) {
    return rawTag.trim();
  }
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
}

@Component({
  imports: [DecimalPipe, MatDialogModule, MatIconModule],
  selector: 'app-product-details-modal',
  styleUrl: './product-details-modal.scss',
  templateUrl: './product-details-modal.html',
})
export class ProductDetailsModal {
  private readonly dialogRef = inject(
    MatDialogRef<ProductDetailsModal, ProductDetailsModalResult | undefined>,
  );
  private readonly data = inject<ProductDetailsModalData>(MAT_DIALOG_DATA);

  protected readonly product = signal<Product>(this.data.product);
  protected readonly imageLoadFailed = signal<boolean>(false);

  protected readonly sourceLabel = computed<string>(() => {
    const source = this.product().source ?? 'Local';
    return SOURCE_LABELS[source] ?? source;
  });

  protected readonly isExternalSource = computed<boolean>(() => {
    const source = this.product().source;
    return Boolean(source && source !== 'Local');
  });

  protected readonly canImport = computed<boolean>(() => {
    const item = this.product();
    return item.id === EMPTY_PRODUCT_ID && Boolean(item.externalId);
  });

  protected readonly hasImage = computed<boolean>(
    () => Boolean(this.product().imageUrl?.trim()) && !this.imageLoadFailed(),
  );

  protected readonly restrictionItems = computed<RestrictionItem[]>(() => {
    const item = this.product();
    const matchedSet = new Set<DietaryRestriction>(item.matchedRestrictions ?? []);
    const ordered: DietaryRestriction[] = [];
    const seen = new Set<DietaryRestriction>();

    for (const r of item.matchedRestrictions ?? []) {
      if (!seen.has(r)) {
        seen.add(r);
        ordered.push(r);
      }
    }

    for (const r of item.restrictedFor ?? []) {
      if (!seen.has(r)) {
        seen.add(r);
        ordered.push(r);
      }
    }

    return ordered.map((value) => ({
      value,
      label: DIETARY_RESTRICTION_LABELS[value] ?? value,
      isMatched: matchedSet.has(value),
    }));
  });

  protected readonly hasMatchedRestrictions = computed<boolean>(() =>
    this.restrictionItems().some((r) => r.isMatched),
  );

  protected readonly micronutrientItems = computed<MicronutrientItem[]>(() => {
    const m = this.product().micronutrients;
    if (!m) {
      return [];
    }

    const candidates: Array<{ label: string; value: number | null | undefined; unit: string }> = [
      { label: 'Вітамін A', value: m.vitaminAMcg, unit: 'мкг' },
      { label: 'Вітамін C', value: m.vitaminCMg, unit: 'мг' },
      { label: 'Вітамін D', value: m.vitaminDMcg, unit: 'мкг' },
      { label: 'Вітамін B12', value: m.vitaminB12Mcg, unit: 'мкг' },
      { label: 'Кальцій', value: m.calciumMg, unit: 'мг' },
      { label: 'Залізо', value: m.ironMg, unit: 'мг' },
      { label: 'Калій', value: m.potassiumMg, unit: 'мг' },
      { label: 'Натрій', value: m.sodiumMg, unit: 'мг' },
    ];

    return candidates
      .filter((c): c is MicronutrientItem => typeof c.value === 'number' && Number.isFinite(c.value))
      .map((c) => ({ label: c.label, value: c.value, unit: c.unit }));
  });

  protected readonly formattedAllergens = computed<string[]>(() => {
    const raw = this.product().allergens ?? [];
    return Array.from(new Set(raw.map(formatTagLabel).filter((v) => v.length > 0)));
  });

  protected readonly formattedTraces = computed<string[]>(() => {
    const raw = this.product().traces ?? [];
    return Array.from(new Set(raw.map(formatTagLabel).filter((v) => v.length > 0)));
  });

  protected readonly hasIngredientsOrAllergens = computed<boolean>(
    () =>
      Boolean(this.product().ingredientsText?.trim()) ||
      this.formattedAllergens().length > 0 ||
      this.formattedTraces().length > 0,
  );

  protected onImageError(): void {
    this.imageLoadFailed.set(true);
  }

  protected onClose(): void {
    this.dialogRef.close();
  }

  protected onAddToDiary(): void {
    this.dialogRef.close({ action: 'addToDiary', product: this.product() });
  }

  protected onImport(): void {
    this.dialogRef.close({ action: 'import', product: this.product() });
  }
}
