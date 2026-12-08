# Commit and pull request titles

- Use the repository's historical **Conventional Commits** style for human-written commits and every PR title, including drafts and later edits: `type(scope): Summary` or `type: Summary`; `!` may mark a breaking change. Write an English imperative summary starting with a capital letter, matching the existing `Add`, `Fix`, `Align`, `Publish`, and `Enforce` subjects.
- Historical references: `feat(web): Add LAN browser remote with shared Google TV logic`, `fix(ui): Align TV settings with the navigation actions`, and `ci(release): Publish Docker image through Production registry`. Older cross-cutting subjects such as `feat: Add bilingual UI and a Windows installer` show that a scope is optional, not forbidden.
- Use an established type: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, or `revert`. An area such as `web`, `ui`, or `remote` is a **scope**, never a type.
- Correct: `feat(web): Add QR browser access`; `fix(ui): Align remote controls`; `ci: Publish Docker images`.
- Incorrect: `web: Add QR browser access`; `ui: Align remote controls`; `Add QR browser access`.
- Before deciding a naming convention, inspect historical PRs and commits; inspect PR rename history when a title has been corrected before. Do not infer the convention from your own incorrect recent titles. Validate the complete proposed title before creating or renaming a PR, then read the saved title back. Generic skill examples suggesting an area-only prefix do not override this user requirement.
- CI validates titles on PR creation, edits, reopening, synchronization, and readiness for review. Do not rewrite already published commit history to repair a PR title.
