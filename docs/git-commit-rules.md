# Git Commit Guidelines

This project follows the **Conventional Commits** standard in a concise format:

```text
<type>: <short description> (NTA-X)
```

Keep descriptions short, imperative, lowercase, and without a trailing period. Include the uppercase Jira issue key (e.g., `(NTA-59)`) when working on a tracked story or task.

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
   You may include an optional generic module scope in parentheses if it clarifies the area (do NOT use framework names like `angular` in commit messages or scopes):
   - `feat(api): add products search controller`
   - `feat(frontend): add water log card component`
   - `fix(domain): validate user height bounds`
   - `docs(specs): update food diary contract`

4. **One Logical Change per Commit**:
   - Avoid bundling unrelated changes (e.g. don't combine a refactoring of user profile with a bug fix in water tracking).

---

## 3. Jira Keys, Branches, and Pull Requests

1. **Jira Key in Commits**:
   - Append the uppercase Jira key in parentheses at the end of the subject line: `<type>: <short description> (NTA-X)` (or `<type>(scope): <short description> (NTA-X)`).
   - Always keep the key uppercase with a hyphen (`NTA-59`, not `nta-59`) so GitHub/Jira links it automatically, and keep the full header under **72 characters**.
   - For **TDD cycles**, create separate commits per stage:
     - Red: `test: add failing boundary tests for calorie limit (NTA-59)`
     - Green: `feat: implement calorie limit monitor (NTA-59)` (or `fix: reject non-positive daily limit (NTA-59)`)
     - Refactor: `refactor: extract warning threshold constant (NTA-59)`

2. **Branch Naming**:
   - Format: `<type>/<JIRA-KEY>-short-description`
   - Examples: `feat/NTA-59-calorie-limit`, `test/NTA-56-goal-tests`, `docs/NTA-61-test-cases`

3. **Pull Requests**:
   - **PR Title**: Use the same `<type>: <short description> (NTA-X)` format as commit messages so Jira links the PR automatically.
   - **PR Description**: Briefly state the Jira key (`NTA-X`), covered test cases (`TC-xx`) or changes made, and test results (`dotnet test`; for TDD stories, include Red/Green run outputs).
   - **Merge Strategy for TDD**: Use **Create a merge commit** (or **Rebase and merge**) instead of **Squash and merge**, so the `test:` → `feat:`/`fix:` → `refactor:` commit history stays intact in `main`.

---

## 4. Quick Reference Examples

```bash
# New feature
git commit -m "feat: add mifflin-st jeor calorie calculation (NTA-56)"

# Bug fix
git commit -m "fix: prevent division by zero in water progress (NTA-62)"

# Documentation / Specs
git commit -m "docs: add jira and pr conventions to commit rules"

# Tests
git commit -m "test: add unit tests for product service (NTA-57)"

# Configuration / Packages
git commit -m "chore: configure cors for frontend client"
```

