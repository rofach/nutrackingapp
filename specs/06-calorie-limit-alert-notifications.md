# Feature Spec: Calorie Limit Alert Notifications & Test Doubles (NTA-77)

## 1. Overview & User Story

- **Feature ID**: `NTA-77`
- **Related Feature**: `NTA-59` (Calorie Limit Monitoring)
- **Module**: Nutrition Goals
- **Target Audience**: Users tracking daily calorie intake who need timely limit alerts without notification spam
- **User Story**:
  > As a user tracking my daily calorie intake, I want to receive an external alert notification at most once per day when my consumption reaches the `Warning` (`>= 80%`) or `Exceeded` (`> 100%`) zone, so that I can adjust my diet without being spammed by repeated alerts on the same day.

---

## 2. Business Rules & Logic

### 2.1 External Notification Abstraction

Calorie limit alerting is extracted behind an explicit dependency boundary:

```csharp
public sealed record CalorieLimitAlert(
    DateOnly Date,
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories
);

public sealed record CalorieAlertNotificationResult(
    bool IsSent,
    string? Message = null
);

public interface ICalorieAlertNotifier
{
    CalorieAlertNotificationResult Notify(CalorieLimitAlert alert);
}
```

- `ICalorieAlertNotifier` is injected into `CalorieLimitMonitor` via constructor Dependency Injection (`ArgumentNullException.ThrowIfNull`).
- A default infrastructure implementation (`LoggingCalorieAlertNotifier`) is registered in `Infrastructure/DependencyInjection.cs`.

### 2.2 Notification Trigger Conditions

Given a valid `EvaluateCalorieLimitDto`:
- Evaluation date resolves to `dto.Date ?? DateOnly.FromDateTime(DateTime.UtcNow)`.
- Status is determined using the existing `NTA-59` thresholds:
  - `Normal`: `0 <= ConsumedCalories < 0.8 * DailyLimitCalories` -> **No notification** (`ICalorieAlertNotifier.Notify` is never called).
  - `Warning`: `0.8 * DailyLimitCalories <= ConsumedCalories <= DailyLimitCalories` -> **Qualifies for notification**.
  - `Exceeded`: `ConsumedCalories > DailyLimitCalories` -> **Qualifies for notification**.
- On validation failure (`DailyLimitCalories <= 0` or `ConsumedCalories < 0`), `ICalorieAlertNotifier.Notify` is **never called**.

### 2.3 Once-Per-Day Deduplication Rule

- At most **one** alert notification is successfully sent per calendar date (`DateOnly`).
- If an alert has already been sent (`IsSent == true`) for a given `DateOnly`, subsequent qualifying evaluations (`Warning` or `Exceeded`) on the **same date** must **not** invoke `ICalorieAlertNotifier.Notify`.
- Evaluations on a **different date** (e.g., the next day) are tracked independently and trigger a fresh notification if qualifying.
- Deduplication state is maintained per `CalorieLimitMonitor` instance in a thread-safe collection (no mutable `static` state).

### 2.4 Response & Error Handling

- **Predefined positive response** (`IsSent == true`): The date is recorded as notified; `CalorieLimitStatusDto` returns `AlertSent = true` and `AlertMessage = response.Message`.
- **Predefined negative/suppressed response** (`IsSent == false`): The date is **not** marked as notified (allowing later delivery); `CalorieLimitStatusDto` returns `AlertSent = false` and `AlertMessage = response.Message`.
- **External dependency exception**: If `ICalorieAlertNotifier.Notify` throws an exception, `CalorieLimitMonitor` catches it gracefully without failing the calorie status evaluation. The domain calculation result (`Status`, `PercentageUsed`, `ExceededByCalories`) is still returned in `Result.Success(...)` with `AlertSent = false` and a safe `AlertMessage` (`"Alert notification delivery failed."`), and the date is **not** marked as notified.

---

## 3. Updated DTO Contract

Backward-compatible extension of `NTA-59` DTOs (positional records with optional defaults):

```csharp
public record EvaluateCalorieLimitDto(
    double ConsumedCalories,
    double DailyLimitCalories,
    DateOnly? Date = null
);

public record CalorieLimitStatusDto(
    CalorieLimitStatus Status,
    double ConsumedCalories,
    double DailyLimitCalories,
    double PercentageUsed,
    double ExceededByCalories,
    bool AlertSent = false,
    string? AlertMessage = null
);
```

### Example Request (`POST /api/v1/nutrition-goals/calorie-limit/evaluate`)

```json
{
  "consumedCalories": 1600.0,
  "dailyLimitCalories": 2000.0,
  "date": "2026-11-25"
}
```

### Example Response (`200 OK`)

```json
{
  "status": "Warning",
  "consumedCalories": 1600.0,
  "dailyLimitCalories": 2000.0,
  "percentageUsed": 80.0,
  "exceededByCalories": 0.0,
  "alertSent": true,
  "alertMessage": "Alert sent"
}
```

---

## 4. Layer Responsibilities

| Layer | Artifact | Responsibility |
|---|---|---|
| **Domain** | `ICalorieAlertNotifier`, `CalorieLimitAlert`, `CalorieAlertNotificationResult` | External notification port and immutable value records |
| **Application** | `CalorieLimitMonitor` | Evaluates calorie status, enforces once-per-day alert deduplication, delegates alerting to `ICalorieAlertNotifier`, handles responses/errors |
| **Application** | `EvaluateCalorieLimitDto`, `CalorieLimitStatusDto` | Backward-compatible positional record DTOs with optional `Date`, `AlertSent`, `AlertMessage` |
| **Infrastructure** | `LoggingCalorieAlertNotifier` | Default `ICalorieAlertNotifier` implementation registered in DI |
| **Tests** | `CalorieLimitAlertNotificationTests` | xUnit + Moq mock tests and dedicated stub tests |

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Warning boundary triggers once with exact arguments)**: Given calorie intake reaches `80%` (`1600 / 2000 kcal`) on a date not yet notified, When evaluated, Then `ICalorieAlertNotifier.Notify` is called exactly once (`Times.Once`) with matching `Date`, `Status = Warning`, `ConsumedCalories = 1600`, `DailyLimitCalories = 2000`, `PercentageUsed = 80.0`, and `ExceededByCalories = 0.0`.
2. **AC-2 (Normal intake does not trigger notification)**: Given calorie intake is `< 80%` (`1500 / 2000 kcal`), When evaluated, Then `ICalorieAlertNotifier.Notify` is not called (`Times.Never`) and `AlertSent` is `false`.
3. **AC-3 (Same-day deduplication)**: Given a notification for a specific date has already been sent, When another qualifying intake (`Warning` or `Exceeded`) is evaluated on the same date, Then no duplicate notification is sent (`Times.Never` for the subsequent call) and `AlertSent` is `false`.
4. **AC-4 (Stub predefined response and error handling)**: Given a stub returns predefined data (`IsSent = true/false` with custom `Message`) or throws an exception, When evaluated, Then the service handles the response or error gracefully without breaking expected domain status calculation.

---

## 6. Test Cases & Boundary Scenarios

| ID | Test Double | Scenario / Input (`DailyLimit = 2000`) | Expected Result |
|---|---|---|---|
| **TC-21** | Mock (`Moq`) | `Consumed = 1600` (`80.0%`), date `2026-11-25` | `Status = Warning`, `AlertSent = true`, `Notify` invoked `Times.Once` |
| **TC-22** | Mock (`Moq`) | `Consumed = 1600` (`Warning`) & `2200` (`Exceeded`), date `2026-11-25` | `Notify` arguments verified via `It.Is<CalorieLimitAlert>(...)` for all fields |
| **TC-23** | Mock (`Moq`) | `Consumed = 1500` (`75.0%`) / `1599.9` (`Normal`) or invalid input | `Notify` invoked `Times.Never`, `AlertSent = false` |
| **TC-24** | Mock (`Moq`) | Two qualifying evaluations on `2026-11-25`, then one on `2026-11-26` | `Notify` called once for `2026-11-25` (`Times.Never` on repeat), and once for `2026-11-26` |
| **TC-25** | Stub | Stub returns predefined result (`IsSent = true`/`false` + message) or throws exception | Domain `Result.Success` with accurate `Status`/`PercentageUsed` preserved; `AlertSent` and `AlertMessage` handled gracefully |
