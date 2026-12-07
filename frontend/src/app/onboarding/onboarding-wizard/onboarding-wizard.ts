import { DecimalPipe, NgOptimizedImage } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router } from '@angular/router';
import { EMPTY, catchError, finalize } from 'rxjs';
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
import { AuthService } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { OnboardingService } from '../../core/services/onboarding.service';
import { ProfileService } from '../../core/services/profile.service';
import {
  CalculateNutritionGoalDto,
  NutritionGoalResultDto,
} from '../../nutrition-goals/nutrition-goals.models';
import { NutritionGoalsService } from '../../nutrition-goals/nutrition-goals.service';

interface ToggleOption<T extends string> {
  value: T;
  label: string;
  icon?: string;
}

interface ActivityOption {
  value: ActivityLevel;
  label: string;
  multiplier: string;
  description: string;
}

interface MacroBreakdownItem {
  key: 'protein' | 'fat' | 'carbs';
  label: string;
  grams: number;
  percent: number;
  barWidth: number;
  kcalPerGramLabel: string;
}

interface RestrictionOption {
  value: DietaryRestriction;
  label: string;
  description: string;
  icon: string;
  group: 'diet' | 'allergy';
}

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

function positiveNumberValidator(control: AbstractControl): ValidationErrors | null {
  const raw = control.value;
  if (raw === null || raw === undefined || raw === '') {
    return null;
  }
  const num = Number(raw);
  return Number.isFinite(num) && num > 0 ? null : { positive: true };
}

function integerValidator(control: AbstractControl): ValidationErrors | null {
  const raw = control.value;
  if (raw === null || raw === undefined || raw === '') {
    return null;
  }
  const str = String(raw).trim();
  if (!/^-?\d+$/.test(str)) {
    return { integer: true };
  }
  return Number.isInteger(Number(str)) ? null : { integer: true };
}

@Component({
  selector: 'app-onboarding-wizard',
  imports: [DecimalPipe, MatIconModule, MatProgressSpinnerModule, NgOptimizedImage, ReactiveFormsModule],
  templateUrl: './onboarding-wizard.html',
  styleUrl: './onboarding-wizard.scss',
})
export class OnboardingWizard implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly nutritionGoalsService = inject(NutritionGoalsService);
  private readonly profileService = inject(ProfileService);
  private readonly onboardingService = inject(OnboardingService);
  private readonly notificationService = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentStep = signal<1 | 2>(1);
  protected readonly isCalculating = signal(false);
  protected readonly isSaving = signal(false);
  protected readonly errorState = signal<ApiErrorDto | null>(null);
  protected readonly result = signal<NutritionGoalResultDto | null>(null);
  protected readonly calculatedPayload = signal<CalculateNutritionGoalDto | null>(null);
  protected readonly selectedRestrictions = signal<DietaryRestriction[]>([]);

  private hasEditedRestrictions = false;

  protected readonly genderOptions: readonly ToggleOption<Gender>[] = [
    { value: 'Male', label: 'Чоловіча', icon: 'male' },
    { value: 'Female', label: 'Жіноча', icon: 'female' },
  ];

  protected readonly goalOptions: readonly ToggleOption<NutritionGoal>[] = [
    { value: 'WeightLoss', label: 'Схуднення' },
    { value: 'Maintenance', label: 'Підтримка ваги' },
    { value: 'WeightGain', label: 'Набір маси' },
  ];

  protected readonly activityOptions: readonly ActivityOption[] = [
    {
      value: 'Sedentary',
      label: 'Малорухливий',
      multiplier: '× 1.2',
      description: 'Сидяча робота, мінімум фізичної активності',
    },
    {
      value: 'LightlyActive',
      label: 'Легка активність',
      multiplier: '× 1.375',
      description: 'Легкі тренування або прогулянки 1–3 рази/тиждень',
    },
    {
      value: 'ModeratelyActive',
      label: 'Помірна активність',
      multiplier: '× 1.55',
      description: 'Регулярні тренування 3–5 разів/тиждень',
    },
    {
      value: 'VeryActive',
      label: 'Висока активність',
      multiplier: '× 1.725',
      description: 'Інтенсивні тренування 6–7 разів/тиждень',
    },
    {
      value: 'ExtraActive',
      label: 'Екстремальна активність',
      multiplier: '× 1.9',
      description: 'Фізична праця або тренування двічі на день',
    },
  ];

  protected readonly restrictionOptions: readonly RestrictionOption[] = (
    Object.entries(DIETARY_RESTRICTION_LABELS) as [DietaryRestriction, string][]
  ).map(([value, label]) => ({
    value,
    label,
    ...RESTRICTION_META[value],
  }));

  protected readonly dietOptions = this.restrictionOptions.filter((o) => o.group === 'diet');
  protected readonly allergyOptions = this.restrictionOptions.filter((o) => o.group === 'allergy');

  protected readonly form = this.fb.nonNullable.group({
    gender: this.fb.nonNullable.control<Gender>('Male', [Validators.required]),
    weightKg: this.fb.control<number | null>(null, [
      Validators.required,
      positiveNumberValidator,
      Validators.max(400),
    ]),
    heightCm: this.fb.control<number | null>(null, [
      Validators.required,
      Validators.min(50),
      Validators.max(260),
    ]),
    age: this.fb.control<number | null>(null, [
      Validators.required,
      integerValidator,
      Validators.min(10),
      Validators.max(120),
    ]),
    activityLevel: this.fb.nonNullable.control<ActivityLevel>('ModeratelyActive', [
      Validators.required,
    ]),
    goal: this.fb.nonNullable.control<NutritionGoal>('WeightLoss', [Validators.required]),
  });

  protected readonly selectedGoalLabel = computed(() => {
    const goal = this.calculatedPayload()?.goal ?? this.form.controls.goal.value;
    return this.goalOptions.find((option) => option.value === goal)?.label ?? '';
  });

  protected readonly selectedRestrictionsCount = computed(() => this.selectedRestrictions().length);

  protected readonly macroCards = computed<readonly MacroBreakdownItem[]>(() => {
    const current = this.result();
    if (!current) {
      return [];
    }

    const totalCalories = current.targetCalories > 0 ? current.targetCalories : 1;
    const proteinPct = Math.round(((current.proteinGrams * 4) / totalCalories) * 100);
    const fatPct = Math.round(((current.fatGrams * 9) / totalCalories) * 100);
    const carbsPct = Math.round(((current.carbsGrams * 4) / totalCalories) * 100);

    return [
      {
        key: 'protein',
        label: 'Білки',
        grams: current.proteinGrams,
        percent: proteinPct,
        barWidth: Math.min(100, Math.max(0, proteinPct)),
        kcalPerGramLabel: '4 ккал/г',
      },
      {
        key: 'fat',
        label: 'Жири',
        grams: current.fatGrams,
        percent: fatPct,
        barWidth: Math.min(100, Math.max(0, fatPct)),
        kcalPerGramLabel: '9 ккал/г',
      },
      {
        key: 'carbs',
        label: 'Вуглеводи',
        grams: current.carbsGrams,
        percent: carbsPct,
        barWidth: Math.min(100, Math.max(0, carbsPct)),
        kcalPerGramLabel: '4 ккал/г',
      },
    ];
  });

  ngOnInit(): void {
    const existingProfile = this.profileService.profile();
    if (existingProfile) {
      this.prefillFromProfile(existingProfile);
    }

    this.profileService
      .loadProfile()
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((profile) => this.prefillFromProfile(profile));
  }

  protected selectGender(gender: Gender): void {
    this.form.controls.gender.setValue(gender);
    this.form.controls.gender.markAsDirty();
    this.form.controls.gender.markAsTouched();
  }

  protected selectActivityLevel(level: ActivityLevel): void {
    this.form.controls.activityLevel.setValue(level);
    this.form.controls.activityLevel.markAsDirty();
    this.form.controls.activityLevel.markAsTouched();
  }

  protected selectGoal(goal: NutritionGoal): void {
    this.form.controls.goal.setValue(goal);
    this.form.controls.goal.markAsDirty();
    this.form.controls.goal.markAsTouched();
  }

  protected isRestrictionSelected(value: DietaryRestriction): boolean {
    return this.selectedRestrictions().includes(value);
  }

  protected toggleRestriction(value: DietaryRestriction): void {
    if (this.isSaving()) {
      return;
    }

    this.hasEditedRestrictions = true;
    this.errorState.set(null);
    this.selectedRestrictions.update((current) =>
      current.includes(value) ? current.filter((item) => item !== value) : [...current, value],
    );
  }

  protected onCalculateAndNext(): void {
    if (this.isCalculating()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    if (raw.weightKg === null || raw.heightCm === null || raw.age === null) {
      this.form.markAllAsTouched();
      return;
    }

    const payload: CalculateNutritionGoalDto = {
      gender: raw.gender,
      age: Number(raw.age),
      weightKg: Number(raw.weightKg),
      heightCm: Number(raw.heightCm),
      activityLevel: raw.activityLevel,
      goal: raw.goal,
    };

    this.errorState.set(null);
    this.isCalculating.set(true);

    this.nutritionGoalsService
      .calculateGoals(payload)
      .pipe(
        finalize(() => this.isCalculating.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (res) => {
          this.calculatedPayload.set(payload);
          this.result.set(res);
          this.currentStep.set(2);
        },
        error: (err: unknown) => {
          this.errorState.set(extractApiError(err));
        },
      });
  }

  protected onBack(): void {
    if (this.isSaving()) {
      return;
    }
    this.errorState.set(null);
    this.currentStep.set(1);
  }

  protected onSkipOnboarding(): void {
    if (this.isCalculating() || this.isSaving()) {
      return;
    }

    this.onboardingService.markCompleted(this.authService.currentUser()?.id);
    this.notificationService.showInfo(
      'Використано базову норму 2000 ккал/день. Ви можете розрахувати персональну норму пізніше.',
    );
    void this.router.navigateByUrl('/diary');
  }

  protected onSkipRestrictions(): void {
    this.saveProfile([]);
  }

  protected onSaveAndFinish(): void {
    this.saveProfile([...this.selectedRestrictions()]);
  }

  private saveProfile(restrictions: DietaryRestriction[]): void {
    const payload = this.calculatedPayload();
    if (!payload || this.isSaving() || this.isCalculating()) {
      return;
    }

    const userId = this.authService.currentUser()?.id;

    if (payload.weightKg < 20) {
      if (restrictions.length > 0) {
        this.errorState.set(null);
        this.isSaving.set(true);
        this.profileService
          .updateDietaryRestrictions({ dietaryRestrictions: restrictions })
          .pipe(
            finalize(() => this.isSaving.set(false)),
            takeUntilDestroyed(this.destroyRef),
          )
          .subscribe({
            next: () => {
              this.onboardingService.markCompleted(userId);
              this.notificationService.showInfo(
                'Дієтичні обмеження збережено. Для збереження антропометрії вага має бути не менше 20 кг.',
              );
              void this.router.navigateByUrl('/diary');
            },
            error: (err: unknown) => {
              this.errorState.set(extractApiError(err));
            },
          });
        return;
      }

      this.onboardingService.markCompleted(userId);
      this.notificationService.showInfo(
        'Для збереження антропометрії в профілі вага має бути не менше 20 кг. Використано поточні налаштування профілю.',
      );
      void this.router.navigateByUrl('/diary');
      return;
    }

    this.errorState.set(null);
    this.isSaving.set(true);

    const currentProfile = this.profileService.profile();
    const displayName =
      currentProfile?.displayName ?? this.authService.currentUser()?.displayName ?? null;

    this.profileService
      .updateProfile({
        displayName,
        age: payload.age,
        gender: payload.gender,
        heightCm: payload.heightCm,
        weightKg: payload.weightKg,
        activityLevel: payload.activityLevel,
        goal: payload.goal,
        dietaryRestrictions: restrictions,
      })
      .pipe(
        finalize(() => this.isSaving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.onboardingService.markCompleted(userId);
          this.notificationService.showSuccess(
            restrictions.length > 0
              ? 'Персональну норму калорій та дієтичні обмеження збережено в профілі.'
              : 'Персональну норму калорій та БЖВ збережено в профілі.',
          );
          void this.router.navigateByUrl('/diary');
        },
        error: (err: unknown) => {
          this.errorState.set(extractApiError(err));
        },
      });
  }

  private prefillFromProfile(profile: UserProfileDto): void {
    if (!this.form.dirty) {
      this.form.patchValue(
        {
          ...(profile.gender ? { gender: profile.gender } : {}),
          ...(profile.age !== null ? { age: profile.age } : {}),
          ...(profile.weightKg !== null ? { weightKg: profile.weightKg } : {}),
          ...(profile.heightCm !== null ? { heightCm: profile.heightCm } : {}),
          ...(profile.activityLevel ? { activityLevel: profile.activityLevel } : {}),
          ...(profile.goal ? { goal: profile.goal } : {}),
        },
        { emitEvent: false },
      );
    }

    if (!this.hasEditedRestrictions && profile.dietaryRestrictions?.length) {
      this.selectedRestrictions.set([...profile.dietaryRestrictions]);
    }
  }
}
