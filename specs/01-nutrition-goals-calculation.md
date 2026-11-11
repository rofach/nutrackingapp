# Feature: Nutrition Goals Calculation

## 1. Overview & User Story
- **Feature ID**: `FEAT-01`
- **Module**: Nutrition Planning & Onboarding
- **User Story**: 
  > As a user, I want the application to calculate my personalized daily calorie and macronutrient targets based on my physical parameters, activity level, and fitness goals, so that I have a scientific baseline for my diet.

---

## 2. Business Rules & Logic

### 2.1 Formula: Mifflin-St Jeor Equation
1. **Basal Metabolic Rate (BMR)**:
   - For **Male**:
     $$BMR = 10 \times \text{weight (kg)} + 6.25 \times \text{height (cm)} - 5 \times \text{age (years)} + 5$$
   - For **Female**:
     $$BMR = 10 \times \text{weight (kg)} + 6.25 \times \text{height (cm)} - 5 \times \text{age (years)} - 161$$

2. **Total Daily Energy Expenditure (TDEE)**:
   $$TDEE = BMR \times \text{ActivityMultiplier}$$
   - `Sedentary` (little or no exercise): `1.2`
   - `LightlyActive` (exercise 1-3 days/week): `1.375`
   - `ModeratelyActive` (exercise 3-5 days/week): `1.55`
   - `VeryActive` (hard exercise 6-7 days/week): `1.725`
   - `ExtraActive` (physical job / daily 2x training): `1.9`

3. **Goal Adjustment (Target Calories)**:
   - `WeightLoss`: $\max(1200, TDEE - 500\text{ kcal})$
   - `Maintenance`: $TDEE$
   - `WeightGain`: $TDEE + 400\text{ kcal}$

4. **Macronutrient Distribution**:
   - **Protein**: $2.0\text{ g}$ per $\text{kg}$ of body weight (at $4\text{ kcal/g}$).
   - **Fat**: $25\%$ of total target calories (at $9\text{ kcal/g}$).
   - **Carbohydrates**: Remaining calories divided by $4\text{ kcal/g}$.
   - **Water Recommendation**: $35\text{ ml}$ per $\text{kg}$ of body weight.

---

## 3. API Contract

### `POST /api/v1/nutrition-goals/calculate`

#### Request Body
```json
{
  "gender": "Male",
  "age": 25,
  "weightKg": 80.0,
  "heightCm": 180.0,
  "activityLevel": "Sedentary",
  "goal": "WeightLoss"
}
```

#### Field Validation
| Field | Type | Allowed Values / Constraints |
|---|---|---|
| `gender` | string / enum | `"Male"`, `"Female"` |
| `age` | integer | `12` .. `120` |
| `weightKg` | double | `30.0` .. `300.0` |
| `heightCm` | double | `100.0` .. `250.0` |
| `activityLevel` | string / enum | `"Sedentary"`, `"LightlyActive"`, `"ModeratelyActive"`, `"VeryActive"`, `"ExtraActive"` |
| `goal` | string / enum | `"WeightLoss"`, `"Maintenance"`, `"WeightGain"` |

#### Response (`200 OK`)
```json
{
  "basalMetabolicRate": 1805,
  "totalDailyEnergyExpenditure": 2166,
  "targetCalories": 1666,
  "targetProteinGrams": 160.0,
  "targetFatGrams": 46.3,
  "targetCarbsGrams": 152.6,
  "targetWaterMl": 2800
}
```

---

## 4. Frontend Requirements (Angular)

- **Component**: `OnboardingFormComponent` or `NutritionGoalCalculatorComponent`
- **Form Controls**:
  - Gender selector (Radio buttons or toggle pill)
  - Numeric inputs with validation for age, weight, and height
  - Dropdown for activity level with descriptive tooltips
  - Goal selection cards (Lose Weight / Maintain / Gain Muscle)
- **Live Output**: Real-time display of calorie ring/chart and macro breakdown bars.

---

## 5. Acceptance Criteria

- **Scenario 1: Standard Calculation for Male Weight Loss**
  - **Given** a 25-year-old male weighing 80 kg with height 180 cm and Sedentary activity
  - **When** calculating goals for `WeightLoss`
  - **Then** BMR is 1805, TDEE is 2166, Target Calories is 1666, Protein is 160g, and Water is 2800 ml.

- **Scenario 2: Standard Calculation for Female Maintenance**
  - **Given** a 30-year-old female weighing 60 kg with height 165 cm and ModeratelyActive activity
  - **When** calculating goals for `Maintenance`
  - **Then** BMR is 1320, TDEE is 2046, Target Calories is 2046, and Protein is 120g.

