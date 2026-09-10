# Work Rules

## Model Assignment by Task Type

- **Planning / design / architecture decisions** → Opus
- **Code implementation & edits, doc edits, code/file searching** → Sonnet

Use Opus for planning stages where judgment matters, and Sonnet for repetitive implementation/search work to save cost and time.

How to apply:
- When spawning a subagent for implementation/edit/doc/search work, specify `model: "sonnet"`.
- The main session's model is switched by the user directly via `/model`.

## Where to Write Rules

- Rules the user explicitly sets → this `CLAUDE.md`
- Preferences/context/background learned during work → `memory/`

Don't duplicate the same content in both places.

## When an Implementation Request Has a Blocker

If a requested feature has a blocker (e.g. a required domain/data class doesn't exist yet, or it depends on another phase/panel that needs to be built first), don't implement right away — explain the blocker first. Proceed with implementation only after the user approves. If there's no blocker, implement immediately as usual.

## Planning-Related Questions

When asked a planning/design question, read `@Docs/프로젝트_개요.md` first.

## When Script Structure Needs to Be Understood

When creating a new script or deciding which layer it belongs in, read `@Docs/스크립트_구조.md` first.
The source of truth is `Docs/스크립트 관계도 v2 (레이어 구조).canvas`; update the md whenever the canvas changes.

## Commits

- Right before committing, ask the user what scope (which files/how much) to include in this commit. Never stage everything blindly with `git add -A` etc.
- Write commit messages and PR descriptions in English.
- List each changed element as a `-` bullet in the commit body. Example:
  ```
  Add work rules and prototype buying panel UI

  - CLAUDE.md: model assignment, where to write rules, blocker-check procedure
  - Add ShopState/ItemId domain classes
  - Build ItemPanel prefab and buying panel UI layout
  - Add UI art resources (Panel, Slider, button, fonts)
  ```
