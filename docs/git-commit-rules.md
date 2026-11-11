# Git Commit Guidelines

This project follows the **Conventional Commits** standard in a concise format:

```text
<type>: <short description>
```

Keep descriptions short, imperative, lowercase, and without a trailing period.

---

## 1. Commit Types

| Type | When to Use | Example |
|---|---|---|
| `feat` | Adding a new feature or endpoint | `feat: add water tracking endpoint` |
| `fix` | Bug fix in business logic or API | `fix: correct Mifflin-St Jeor bmr formula` |
| `docs` | Documentation or specs updates | `docs: add food diary feature spec` |
| `refactor` | Code restructuring without changing behavior | `refactor: extract macro calculator helper` |
| `test` | Adding or updating unit/integration tests | `test: add tests for goal calculation` |
| `chore` | Build tools, packages, configs, or gitignore | `chore: update ef core packages` |
| `style` | Formatting, linting, missing semicolons | `style: reformat controller routes` |
| `perf` | Performance optimizations | `perf: optimize product search query` |

---

## 2. Rules & Best Practices

1. **Keep it Short and Direct**:
   - Limit the summary line to **50-72 characters**.
   - Prefer concise phrases over lengthy paragraphs.
   - Good: `fix: handle negative grams in diary entry`
   - Bad: `fixed the issue where users could enter negative numbers when saving meal entries in the database which caused errors`

2. **Use Imperative Mood**:
   - Write "add", not "added" or "adds".
   - Write "fix", not "fixed" or "fixes".

3. **Scope (Optional)**:
   You may include an optional scope in parentheses if it clarifies the module:
   - `feat(api): add products search controller`
   - `feat(angular): add water log card component`
   - `fix(domain): validate user height bounds`
   - `docs(specs): update food diary contract`

4. **One Logical Change per Commit**:
   - Avoid bundling unrelated changes (e.g. don't combine a refactoring of user profile with a bug fix in water tracking).

---

## 3. Quick Reference Examples

```bash
# New feature
git commit -m "feat: add mifflin-st jeor calorie calculation"

# Bug fix
git commit -m "fix: prevent division by zero in water progress"

# Documentation / Specs
git commit -m "docs: add commit conventions guide"

# Tests
git commit -m "test: add unit tests for product service"

# Configuration / Packages
git commit -m "chore: configure cors for angular client"
```

