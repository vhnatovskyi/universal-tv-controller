# Pull request titles

- The user requires **Conventional Commits** for every PR title, including draft PRs and later title edits: `type(scope): Summary` or `type: Summary`; `!` may mark a breaking change.
- Use an established type: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, or `revert`. An area such as `web`, `ui`, or `remote` is a **scope**, never a type.
- Correct: `feat(web): Add QR browser access`; `fix(ui): Align remote controls`; `ci: Publish Docker images`.
- Incorrect: `web: Add QR browser access`; `ui: Align remote controls`; `Add QR browser access`.
- Before creating or renaming any PR, validate the complete title against this convention. After the API/CLI call, read the saved title back and verify it. Generic skill examples suggesting an area-only prefix do not override this user requirement.
- CI validates titles on PR creation, edits, reopening, synchronization, and readiness for review. Do not rewrite already published commit history to repair a PR title.
