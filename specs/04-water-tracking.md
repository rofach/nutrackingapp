# Feature: Water Tracking

## 1. Overview & User Story
- **Feature ID**: `FEAT-04`
- **Module**: Hydration Tracking
- **User Story**: 
  > As a user, I want quick-add buttons to log my water consumption (e.g., 250ml or 500ml) and see my daily progress towards my hydration target, so that I can maintain optimal hydration throughout the day.

---

## 2. Business Rules & Logic

1. **Quick Logging**:
   - Primary presets: `250 ml` (one glass) and `500 ml` (one bottle).
   - Custom milliliter quantities are also accepted ($> 0\text{ ml}$).
2. **Daily Goal Calculation**:
   - Target is derived from user profile ($35\text{ ml/kg}$, default $2500\text{ ml}$).
3. **Daily Aggregation**:
   - Consumed water is the sum of all water logs for the given calendar day.
   - Progress percentage = $\min(100\%, \frac{\text{Consumed}}{\text{Target}} \times 100)$.

---

## 3. API Contract

### 3.1 `GET /api/v1/water-tracking`
- **Query Parameters**:
  - `userId` (string, required): User ID.
  - `date` (string `yyyy-MM-dd`, optional): Target date; defaults to today.

#### Response (`200 OK`)
```json
{
  "userId": "user-1",
  "date": "2026-11-11",
  "consumedMl": 1250,
  "targetMl": 2500,
  "progressPercentage": 50.0
}
```

---

### 3.2 `POST /api/v1/water-tracking`
Logs a water intake increment.

#### Request Body
```json
{
  "userId": "user-1",
  "date": "2026-11-11",
  "amountMl": 250
}
```

#### Response (`200 OK`)
Returns updated `DailyWaterSummaryDto`.

---

## 4. Frontend Requirements (Angular)

- **Components**:
  - `WaterTrackerCardComponent`: Circular or vertical water fill indicator.
  - Quick action buttons: `+250 ml`, `+500 ml`, `+Custom`.
  - Daily counter: "1,250 / 2,500 ml (50%)".

---

## 5. Acceptance Criteria

- **Scenario 1: Quick-add water updates daily total**
  - **Given** 1000 ml logged for today
  - **When** posting `amountMl: 250`
  - **Then** consumed total becomes 1250 ml and progress percentage updates accordingly.

