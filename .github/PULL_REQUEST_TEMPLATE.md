<!-- First pull request here? Welcome, and thank you. CONTRIBUTING.md explains each item below. If one does not apply, leave it unchecked and say why. A draft pull request is fine for early feedback. -->

## What and why

<!-- What does this pull request change, and why? Link the issue: "Closes #123". -->

## Type of change

- [ ] `fix`: bug fix
- [ ] `feat`: new feature
- [ ] `docs` / `test` / `refactor` / `ci` / `chore`
- [ ] **Breaking change** (public API, behavior): described below and in `CHANGELOG.md`

## Checklist

- [ ] The title is a [Conventional Commit](https://www.conventionalcommits.org/) (`feat(scope): ...`).
- [ ] Tests cover the change, and `dotnet test` passes locally.
- [ ] New public types and members have XML documentation and a row in `docs/api-reference.md`.
- [ ] `README.md` / `docs/` are updated, and the examples compile against the real API.
- [ ] `CHANGELOG.md` has an entry under `## [Unreleased]` for user-visible changes.
- [ ] No API key, handoff link, embed token or secret can reach a log or a client, and the change builds with the AOT and trimming analyzers.

## Breaking changes and migration

<!-- Delete if none. Otherwise: what breaks and how users migrate. -->
