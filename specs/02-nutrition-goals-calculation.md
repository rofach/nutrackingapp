# Feature Spec: Nutrition Goals — Calorie & Macro Calculation (NTA-56)

## 1. Overview & User Story

- **Feature ID**: `NTA-56` (NUT-1)
- **Module**: Nutrition Goals
- **User Story**:
  > As a user, I want to calculate my daily calorie and macronutrient targets based on my physical parameters and fitness goal, so that I have a personalized nutrition plan.

---

## 2. Business Rules & Logic

### 2.1 Mifflin-St Jeor BMR Formula

| Gender | Formula |
|--------|---------|
| Male   | `BMR = 10 * WeightKg + 6.25 * HeightCm - 5 * Age + 5` |
| Female | `BMR = 10 * WeightKg + 6.25 * HeightCm - 5 * Age - 161` |

### 2.2 Activity Level Multipliers

| Level              | Enum Value         | Multiplier |
|--------------------|--------------------|------------|
| Sedentary          | `Sedentary`        | 1.2        |
| Lightly Active     | `LightlyActive`    | 1.375      |
| Moderately Active  | `ModeratelyActive` | 1.55       |
| Very Active        | `VeryActive`       | 1.725      |
| Extra Active       | `ExtraActive`      | 1.9        |

### 2.3 TDEE (Total Daily Energy Expenditure)

```
TDEE = BMR * ActivityLevelMultiplier
```

### 2.4 Target Calories by Goal

| Goal           | Formula              | Safety Floor |
|----------------|----------------------|--------------|
| `WeightLoss`   | `TDEE - 500`         | Minimum **1200 kcal** (if computed value < 1200, clamp to 1200) |
| `Maintenance`  | `TDEE`               | — |
| `WeightGain`   | `TDEE + 300`         | — |

### 2.5 Macronutrient Distribution

Macros are derived from `TargetCalories` and `WeightKg`:

| Macro    | Formula | Notes |
|----------|---------|-------|
| **Protein** | `2.0 * WeightKg` (grams) | Fixed rate per kg of body weight |
| **Fat**     | `0.25 * TargetCalories / 9` (grams) | 25 % of target calories; 1 g fat = 9 kcal |
| **Carbs**   | `Math.Max(0, (TargetCalories - ProteinCalories - FatCalories) / 4)` (grams) | Remainder, clamped to minimum `0`; 1 g protein = 4 kcal, 1 g carb = 4 kcal |

Where:
- `ProteinCalories = ProteinGrams * 4`
- `FatCalories = FatGrams * 9`

All gram values are rounded to **one decimal place** (`Math.Round(value, 1)`).

> **Non-negative carbs guard (NTA-76)**: When `ProteinCalories + FatCalories` exceeds `TargetCalories` (for example, high body weight in `WeightLoss` mode), `CarbsGrams` is clamped to `0` via `Math.Max(0, ...)` before rounding so it can never be negative.

---

## 3. Validation Rules

All validations are implemented via **FluentValidation** (`AbstractValidator<CalculateNutritionGoalDto>`).

| Field          | Rule                                    | Error Code             | Error Message                                        |
|----------------|-----------------------------------------|------------------------|------------------------------------------------------|
| `Gender`       | Must be a defined `Gender` enum value   | `InvalidGender`        | `"Gender must be either 'Male' or 'Female'."`        |
| `Age`          | Must be between 10 and 120 (inclusive)  | `InvalidAge`           | `"Age must be between 10 and 120."`                  |
| `WeightKg`     | Must be >= 20 and <= 400                | `InvalidWeight`        | `"Weight must be at least 20 kg."` / `"Weight must be at most 400 kg."` |
| `HeightCm`     | Must be >= 50 and <= 260                | `InvalidHeight`        | `"Height must be at least 50 cm."` / `"Height must be at most 260 cm."` |
| `ActivityLevel`| Must be a defined `ActivityLevel` enum  | `InvalidActivityLevel` | `"Activity level is not valid."`                     |
| `Goal`         | Must be a defined `NutritionGoal` enum  | `InvalidGoal`          | `"Goal is not valid."`                               |

On validation failure the service returns `Result.Failure(Error.Validation(errorCode, errorMessage))`, which the controller maps to **400 Bad Request** via `result.ToActionResult()`.

> **Shared Anthropometry Bounds (NTA-90)**: `Age` (`10..120`), `WeightKg` (`20..400`), and `HeightCm` (`50..260`) bounds are defined once in `AnthropometryConstants` (`NutritionTrackingApp.Domain.Common`) and shared with `UpdateUserProfileDtoValidator` (`specs/08-auth-and-user-profile.md`) so every valid calculation can be saved to the user profile and vice versa.

---

## 4. Enums

```csharp
public enum Gender { Male, Female }

public enum ActivityLevel { Sedentary, LightlyActive, ModeratelyActive, VeryActive, ExtraActive }

public enum NutritionGoal { WeightLoss, Maintenance, WeightGain }
```

All enums are serialized as **strings** in JSON (`JsonStringEnumConverter`).

---

## 5. API Contract

### 5.1 `POST /api/v1/nutrition-goals/calculate`

Calculates daily calorie and macronutrient targets. This is a **stateless computation** — no data is persisted.

#### Request Body

```json
{
  "gender": "Male",
  "age": 25,
  "weightKg": 80.0,
  "heightCm": 180.0,
  "activityLevel": "ModeratelyActive",
  "goal": "Maintenance"
}
```

#### Request DTO (positional record)

```csharp
public record CalculateNutritionGoalDto(
    Gender Gender,
    int Age,
    double WeightKg,
    double HeightCm,
    ActivityLevel ActivityLevel,
    NutritionGoal Goal
);
```

#### Response DTO (positional record)

```csharp
public record NutritionGoalResultDto(
    double Bmr,
    double Tdee,
    double TargetCalories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);
```

#### Response (`200 OK`)

```json
{
  "bmr": 1805.0,
  "tdee": 2797.8,
  "targetCalories": 2797.8,
  "proteinGrams": 160.0,
  "fatGrams": 77.7,
  "carbsGrams": 364.6
}
```

#### Response (`400 Bad Request`) — validation error

```json
{
  "code": "InvalidAge",
  "message": "Age must be between 10 and 120."
}
```

---

## 6. Calculation Examples (Test Cases)

### TC-01: Male, Maintenance

**Input**: Gender = Male, Age = 25, WeightKg = 80, HeightCm = 180, ActivityLevel = ModeratelyActive, Goal = Maintenance

| Step | Calculation | Result |
|------|-------------|--------|
| BMR  | `10 * 80 + 6.25 * 180 - 5 * 25 + 5` | **1805.0** |
| TDEE | `1805.0 * 1.55` | **2797.8** |
| TargetCalories | TDEE (Maintenance) | **2797.8** |
| ProteinGrams | `2.0 * 80` | **160.0** |
| FatGrams | `0.25 * 2797.8 / 9` | **77.7** |
| CarbsGrams | `(2797.8 - 160 * 4 - 77.7 * 9) / 4` | **364.6** |

### TC-02: Female, Weight Loss

**Input**: Gender = Female, Age = 30, WeightKg = 60, HeightCm = 165, ActivityLevel = LightlyActive, Goal = WeightLoss

| Step | Calculation | Result |
|------|-------------|--------|
| BMR  | `10 * 60 + 6.25 * 165 - 5 * 30 - 161` | **1320.25** |
| TDEE | `1320.25 * 1.375` | **1815.3** |
| TargetCalories | `1815.3 - 500` | **1315.3** |
| ProteinGrams | `2.0 * 60` | **120.0** |
| FatGrams | `0.25 * 1315.3 / 9` | **36.5** |
| CarbsGrams | `(1315.3 - 120 * 4 - 36.5 * 9) / 4` | **126.7** |

### TC-03: Weight Loss — Safety Floor Clamp

**Input**: Gender = Female, Age = 55, WeightKg = 50, HeightCm = 155, ActivityLevel = Sedentary, Goal = WeightLoss

| Step | Calculation | Result |
|------|-------------|--------|
| BMR  | `10 * 50 + 6.25 * 155 - 5 * 55 - 161` | **1032.75** |
| TDEE | `1032.75 * 1.2` | **1239.3** |
| Computed Target | `1239.3 - 500` | **739.3** |
| TargetCalories | Clamped to minimum | **1200.0** |
| ProteinGrams | `2.0 * 50` | **100.0** |
| FatGrams | `0.25 * 1200 / 9` | **33.3** |
| CarbsGrams | `(1200 - 100 * 4 - 33.3 * 9) / 4` | **125.1** |

### TC-04: Weight Gain

**Input**: Gender = Male, Age = 20, WeightKg = 70, HeightCm = 175, ActivityLevel = VeryActive, Goal = WeightGain

| Step | Calculation | Result |
|------|-------------|--------|
| BMR  | `10 * 70 + 6.25 * 175 - 5 * 20 + 5` | **1698.75** |
| TDEE | `1698.75 * 1.725` | **2930.3** |
| TargetCalories | `2930.3 + 300` | **3230.3** |
| ProteinGrams | `2.0 * 70` | **140.0** |
| FatGrams | `0.25 * 3230.3 / 9` | **89.7** |
| CarbsGrams | `(3230.3 - 140 * 4 - 89.7 * 9) / 4` | **465.8** |

### TC-05: Validation Failures

| Input Override     | Expected Error Code | HTTP Status |
|--------------------|---------------------|-------------|
| `Age = 5`          | `InvalidAge`        | 400 |
| `Age = 130`        | `InvalidAge`        | 400 |
| `WeightKg = 19.9`  | `InvalidWeight`     | 400 |
| `WeightKg = 0`     | `InvalidWeight`     | 400 |
| `WeightKg = -5`    | `InvalidWeight`     | 400 |
| `WeightKg = 400.1` | `InvalidWeight`     | 400 |
| `HeightCm = 30`    | `InvalidHeight`     | 400 |
| `HeightCm = 260.1` | `InvalidHeight`     | 400 |

### TC-06: High Weight Deficit — Non-Negative Carbs (NTA-76)

**Input**: Gender = Female, Age = 80, WeightKg = 180, HeightCm = 120, ActivityLevel = Sedentary, Goal = WeightLoss

| Step | Calculation | Result |
|------|-------------|--------|
| BMR  | `10 * 180 + 6.25 * 120 - 5 * 80 - 161` | **1989.0** |
| TDEE | `1989.0 * 1.2` | **2386.8** |
| TargetCalories | `2386.8 - 500` | **1886.8** |
| ProteinGrams | `2.0 * 180` | **360.0** (1440.0 kcal) |
| FatGrams | `0.25 * 1886.8 / 9` | **52.4** (471.6 kcal) |
| CarbsGrams | `Math.Max(0, (1886.8 - 1440.0 - 471.6) / 4)` | **0.0** (clamped from **-6.2**) |

---

## 7. Layer Responsibilities

| Layer | Artifact | Responsibility |
|-------|----------|----------------|
| **Domain** | `Gender`, `ActivityLevel`, `NutritionGoal` enums | Pure enum definitions, no logic |
| **Application** | `CalculateNutritionGoalDto`, `NutritionGoalResultDto` | Positional record DTOs |
| **Application** | `CalculateNutritionGoalDtoValidator` | FluentValidation rules (§3) |
| **Application** | `INutritionGoalService` / `NutritionGoalService` | BMR → TDEE → TargetCalories → Macros; returns `Result<NutritionGoalResultDto>` |
| **Api** | `NutritionGoalsController` | Thin controller; delegates to service, returns `result.ToActionResult()` |

> **Note**: This is a stateless calculation endpoint — no entity, repository, or database persistence is required.

---

## 8. Acceptance Criteria

- **AC-1**: `POST /api/v1/nutrition-goals/calculate` with TC-01 input returns `200 OK` with `bmr = 1805.0`, `proteinGrams = 160.0`.
- **AC-2**: `POST /api/v1/nutrition-goals/calculate` with TC-02 input returns `200 OK` with `bmr = 1320.25`, `proteinGrams = 120.0`.
- **AC-3**: Weight loss calculation that would go below 1200 kcal is clamped to `targetCalories = 1200.0`.
- **AC-4**: TC-04 weight gain returns `targetCalories = 3230.3`.
- **AC-5**: Request with `age = 5` returns `400 Bad Request` with `code = "InvalidAge"`.
- **AC-6**: Request with `weightKg = 0` returns `400 Bad Request` with `code = "InvalidWeight"`.
- **AC-7**: Request with `heightCm = 30` returns `400 Bad Request` with `code = "InvalidHeight"`.
- **AC-8**: All enum fields in request/response are serialized as JSON strings.
- **AC-9** (NTA-76): For high body weight in `WeightLoss` mode (TC-06), `carbsGrams` is clamped to `0` (`>= 0`) and never negative.
- **AC-10** (NTA-76): Request with `weightKg > 400` returns `400 Bad Request` with `code = "InvalidWeight"`, and `heightCm > 260` returns `400 Bad Request` with `code = "InvalidHeight"`.
- **AC-11** (NTA-90): `weightKg` (`20..400`) and `heightCm` (`50..260`) bounds match `PUT /api/v1/profile` (`UpdateUserProfileDtoValidator`); requests with `weightKg < 20` return `400 Bad Request` with `code = "InvalidWeight"`.
