# Feature Spec: Calorie Limit Monitoring (NTA-59)

## 1. Overview & User Story

- **Feature ID**: `NTA-59`
- **Module**: Nutrition Goals
- **Target Audience**: All users tracking their daily calorie intake
- **User Story**:
  > Як користувач, що веде щоденник, я хочу бачити статус свого споживання калорій відносно цілі: нормальний стан (`Normal` при споживанні `< 80%`), наближення до ліміту (`Warning` при `80%–100%`) або перевищення (`Exceeded` при `> 100%`), щоб своєчасно коригувати свій раціон.

---

## 2. Business Rules & Logic

### 2.1 Calorie Limit Status Thresholds

Given `DailyLimitCalories > 0` and `ConsumedCalories >= 0`:

| Status     | Condition                                                | Meaning                              |
|------------|----------------------------------------------------------|--------------------------------------|
| `Normal`   | `0 <= ConsumedCalories < 0.8 * DailyLimitCalories`       | Safe zone (strictly below `80%`)     |
| `Warning`  | `0.8 * DailyLimitCalories <= ConsumedCalories <= DailyLimitCalories` | Approaching or at limit (`80%–100%` inclusive) |
| `Exceeded` | `ConsumedCalories > DailyLimitCalories`                  | Over daily limit (strictly above `100%`) |

### 2.2 Derived Metrics

- `PercentageUsed = Math.Round((ConsumedCalories / DailyLimitCalories) * 100.0, 2)`
- `ExceededByCalories = Math.Round(Math.Max(0.0, ConsumedCalories - DailyLimitCalories), 2)`

### 2.3 Validation Rules

All validations are implemented via **FluentValidation** (`AbstractValidator<EvaluateCalorieLimitDto>`):

| Field                | Rule    | Error Code                | Error Message                                    |
|----------------------|---------|---------------------------|--------------------------------------------------|
| `DailyLimitCalories` | `> 0`   | `InvalidDailyLimit`       | `"Ліміт повинен бути більше нуля"`               |
| `ConsumedCalories`   | `>= 0`  | `InvalidConsumedCalories` | `"Спожиті калорії не можуть бути від'ємними"`    |

On validation failure the service returns `Result.Failure<CalorieLimitStatusDto>(Error.Validation(errorCode, errorMessage))`, mapped to `400 Bad Request` via `result.ToActionResult()`.

---

## 3. Enums

```csharp
public enum CalorieLimitStatus
{
    Normal,
    Warning,
    Exceeded
}
```

Serialized as a JSON string (`JsonStringEnumConverter`).

---

## 4. API Contract

### 4.1 `POST /api/v1/nutrition-goals/calorie-limit/evaluate`

Evaluates the current daily calorie intake status against the target daily limit. Stateless computation.

#### Request DTO (positional record)

```csharp
public record EvaluateCalorieLimitDto(
    double ConsumedCalories,
    double DailyLimitCalories
);
```

#### Request Body Example

```json
{
  "consumedCalories": 1600.0,
  "dailyLimitCalories": 2000.0
}
```

#### Response DTO (positional record)

```csharp
public record CalorieLimitStatusDto(
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories
);
```

#### Response (`200 OK`)

```json
{
  "status": "Warning",
  "consumedCalories": 1600.0,
  "dailyLimitCalories": 2000.0,
  "percentageUsed": 80.0,
  "exceededByCalories": 0.0
}
```

#### Response (`400 Bad Request`)

```json
{
  "code": "InvalidDailyLimit",
  "message": "Ліміт повинен бути більше нуля"
}
```

---

## 5. Layer Responsibilities

| Layer           | Artifact                           | Responsibility                                                   |
|-----------------|------------------------------------|------------------------------------------------------------------|
| **Domain**      | `CalorieLimitStatus` enum          | Pure status enum (`Normal`, `Warning`, `Exceeded`)               |
| **Application** | `EvaluateCalorieLimitDto`, `CalorieLimitStatusDto` | Immutable positional record DTOs                   |
| **Application** | `EvaluateCalorieLimitDtoValidator` | FluentValidation rules for `DailyLimitCalories` and `ConsumedCalories` |
| **Application** | `ICalorieLimitMonitor` / `CalorieLimitMonitor` | Status evaluation logic returning `Result<CalorieLimitStatusDto>` |
| **Api**         | `NutritionGoalsController`         | Thin endpoint delegating to `ICalorieLimitMonitor`               |

---

## 6. Acceptance Criteria (Given-When-Then)

1. **AC-1 (`Normal`)**: Given `DailyLimitCalories = 2000` and `ConsumedCalories = 1500` (`< 80%`), when evaluated, then status is `Normal` and `ExceededByCalories = 0`.
2. **AC-2 (`Warning` at 80% boundary)**: Given `DailyLimitCalories = 2000` and `ConsumedCalories = 1600` (`80%`), when evaluated, then status is `Warning`.
3. **AC-3 (`Warning` at 100% boundary)**: Given `DailyLimitCalories = 2000` and `ConsumedCalories = 2000` (`100%`), when evaluated, then status is `Warning`.
4. **AC-4 (`Exceeded`)**: Given `DailyLimitCalories = 2000` and `ConsumedCalories = 2000.1` (`> 100%`), when evaluated, then status is `Exceeded` and `ExceededByCalories = 0.1`.
5. **AC-5 (Validation failure)**: Given `DailyLimitCalories <= 0`, when evaluated, then service returns `ValidationFailure` (`Error.Validation`) with message `"Ліміт повинен бути більше нуля"`.
6. **AC-6 (Negative consumed calories)**: Given `ConsumedCalories < 0`, when evaluated, then service returns `Error.Validation` (`400 Bad Request`).
