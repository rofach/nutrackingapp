import { DecimalPipe, NgOptimizedImage } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { ApiErrorDto } from '../../core/models/auth.models';
import {
  ActivityLevel,
  DIETARY_RESTRICTION_LABELS,
  DietaryRestriction,
  Gender,
  NutritionGoal,
  UserProfileDto,
} from '../../core/models/profile.models';
import { NotificationService } from '../../core/services/notification.service';
import { ProfileService } from '../../core/services/profile.service';

interface RestrictionOption {
  value: DietaryRestriction;
  label: string;
  description: string;
  icon: string;
  group: 'diet' | 'allergy';
}

const GENDER_LABELS: Record<Gender, string> = {
  Male: 'Чоловіча',
  Female: 'Жіноча',
};

const ACTIVITY_LABELS: Record<ActivityLevel, string> = {
  Sedentary: 'Малорухливий',
  LightlyActive: 'Легка активність',
  ModeratelyActive: 'Помірна активність',
  VeryActive: 'Висока активність',
  ExtraActive: 'Екстремальна активність',
};

const GOAL_LABELS: Record<NutritionGoal, string> = {
  WeightLoss: 'Схуднення',
  Maintenance: 'Підтримка ваги',
  WeightGain: 'Набір маси',
};

const RESTRICTION_META: Record<
  DietaryRestriction,
  { description: string; icon: string; group: 'diet' | 'allergy' }
> = {
  Vegan: {
    description: 'Виключає м’ясо, рибу, молочні продукти, яйця та мед',
    icon: 'eco',
    group: 'diet',
  },
  Vegetarian: {
    description: 'Виключає м’ясо, птицю, рибу та морепродукти',
    icon: 'spa',
    group: 'diet',
  },
  GlutenFree: {
    description: 'Позначає продукти із пшеницею, житом, ячменем та вівсом',
    icon: 'grain',
    group: 'diet',
  },
  LactoseFree: {
    description: 'Позначає молоко, сир, йогурт, вершки та інші молочні продукти',
    icon: 'water_drop',
    group: 'diet',
  },
  NutAllergy: {
    description: 'Деревні горіхи, арахіс, мигдаль, фундук і сліди горіхів',
    icon: 'nutrition',
    group: 'allergy',
  },
  EggAllergy: {
    description: 'Яйця, яєчні продукти, омлети та майонез',
    icon: 'egg',
    group: 'allergy',
  },
  SoyAllergy: {
    description: 'Соя, соєвий соус, тофу, темпе та соєвий лецитин',
    icon: 'grass',
    group: 'allergy',
  },
  SeafoodAllergy: {
    description: 'Риба, креветки, молюски, ракоподібні та ікра',
    icon: 'set_meal',
    group: 'allergy',
  },
};

function areRestrictionSetsEqual(
  first: readonly DietaryRestriction[],
  second: readonly DietaryRestriction[],
): boolean {
  if (first.length !== second.length) {
    return false;
  }

  const firstSorted = [...first].sort();
  const secondSorted = [...second].sort();
  return firstSorted.every((value, index) => value === secondSorted[index]);
}

@Component({
  selector: 'app-profile-page',
  imports: [DecimalPipe, MatIconModule, MatProgressSpinnerModule, NgOptimizedImage, RouterLink],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage implements OnInit {
  private readonly profileService = inject(ProfileService);
  private readonly notificationService = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly profile = this.profileService.profile;
  protected readonly isLoading = signal(false);
  protected readonly isSaving = signal(false);
  protected readonly loadError = signal<ApiErrorDto | null>(null);
  protected readonly saveError = signal<ApiErrorDto | null>(null);
  protected readonly saveSuccessMessage = signal<string | null>(null);
  protected readonly selectedRestrictions = signal<DietaryRestriction[]>([]);

  protected readonly restrictionOptions: readonly RestrictionOption[] = (
    Object.entries(DIETARY_RESTRICTION_LABELS) as [DietaryRestriction, string][]
  ).map(([value, label]) => ({
    value,
    label,
    ...RESTRICTION_META[value],
  }));

  protected readonly dietOptions = this.restrictionOptions.filter((o) => o.group === 'diet');
  protected readonly allergyOptions = this.restrictionOptions.filter((o) => o.group === 'allergy');

  protected readonly displayName = computed(() => {
    const current = this.profile();
    if (!current) {
      return '';
    }
    return current.displayName?.trim() || current.email;
  });

  protected readonly roleLabel = computed(() => {
    const role = this.profile()?.role;
    return role === 'Moderator' ? 'Модератор' : 'Користувач';
  });

  protected readonly genderLabel = computed(() => {
    const gender = this.profile()?.gender;
    return gender ? GENDER_LABELS[gender] : null;
  });

  protected readonly activityLabel = computed(() => {
    const level = this.profile()?.activityLevel;
    return level ? ACTIVITY_LABELS[level] : null;
  });

  protected readonly goalLabel = computed(() => {
    const goal = this.profile()?.goal;
    return goal ? GOAL_LABELS[goal] : null;
  });

  protected readonly hasAnthropometry = computed(() => {
    const current = this.profile();
    return Boolean(
      current &&
        (current.age !== null ||
          current.gender !== null ||
          current.heightCm !== null ||
          current.weightKg !== null ||
          current.activityLevel !== null ||
          current.goal !== null),
    );
  });

  protected readonly selectedCount = computed(() => this.selectedRestrictions().length);

  protected readonly hasUnsavedChanges = computed(() => {
    const saved = this.profile()?.dietaryRestrictions ?? [];
    return !areRestrictionSetsEqual(this.selectedRestrictions(), saved);
  });

  ngOnInit(): void {
    const existing = this.profile();
    if (existing) {
      this.syncFromProfile(existing);
    }

    this.fetchProfile();
  }

  protected fetchProfile(): void {
    if (this.isLoading()) {
      return;
    }

    this.loadError.set(null);
    this.isLoading.set(true);

    this.profileService
      .loadProfile()
      .pipe(
        finalize(() => this.isLoading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (loaded) => {
          if (!this.hasUnsavedChanges()) {
            this.syncFromProfile(loaded);
          }
        },
        error: (err: unknown) => {
          this.loadError.set(extractApiError(err));
        },
      });
  }

  protected isRestrictionSelected(value: DietaryRestriction): boolean {
    return this.selectedRestrictions().includes(value);
  }

  protected toggleRestriction(value: DietaryRestriction): void {
    if (this.isSaving()) {
      return;
    }

    this.saveError.set(null);
    this.saveSuccessMessage.set(null);

    this.selectedRestrictions.update((current) =>
      current.includes(value) ? current.filter((item) => item !== value) : [...current, value],
    );
  }

  protected clearRestrictions(): void {
    if (this.isSaving() || this.selectedRestrictions().length === 0) {
      return;
    }

    this.saveError.set(null);
    this.saveSuccessMessage.set(null);
    this.selectedRestrictions.set([]);
  }

  protected resetChanges(): void {
    if (this.isSaving()) {
      return;
    }

    this.saveError.set(null);
    this.saveSuccessMessage.set(null);
    this.selectedRestrictions.set([...(this.profile()?.dietaryRestrictions ?? [])]);
  }

  protected onSave(): void {
    if (this.isSaving() || !this.hasUnsavedChanges()) {
      return;
    }

    this.saveError.set(null);
    this.saveSuccessMessage.set(null);
    this.isSaving.set(true);

    const payload = [...this.selectedRestrictions()];

    this.profileService
      .updateDietaryRestrictions({ dietaryRestrictions: payload })
      .pipe(
        finalize(() => this.isSaving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (updated) => {
          this.syncFromProfile(updated);
          this.saveSuccessMessage.set(
            'Дієтичні обмеження та алергени збережено. Каталог продуктів оновлено відповідно до ваших налаштувань.',
          );
          this.notificationService.showSuccess('Дієтичні обмеження оновлено');
        },
        error: (err: unknown) => {
          this.saveError.set(extractApiError(err));
        },
      });
  }

  private syncFromProfile(profile: UserProfileDto): void {
    this.selectedRestrictions.set([...(profile.dietaryRestrictions ?? [])]);
  }
}
