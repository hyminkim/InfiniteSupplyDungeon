# Work Rules

## Model Assignment by Task Type

- **Planning / design / architecture decisions** → Opus (main session)
- **Code implementation & edits, doc edits, code/file searching** → Sonnet (subagent)

Use Opus for planning stages where judgment matters, and Sonnet for repetitive implementation/search work to save cost and time.

### Execution flow

This folder's default model is **Opus**, and Opus stays in the main session. Sonnet never takes over
the main session — it only ever runs as a subagent. So any Sonnet-class request runs as:

1. **Opus decides** — settle the design/approach and what "done" looks like before delegating.
   Any judgment call (layer placement, API shape, trade-offs) is made here, not by the subagent.
2. **Sonnet executes** — spawn a subagent with `model: "sonnet"` and hand it a brief specific enough
   that it needs no further judgment: exact files, exact changes, and how to verify.
3. **Opus reviews** — when the subagent returns, Opus independently verifies the result before
   reporting to the user. Never relay a subagent's self-report as if it were verified.
   Verify against artifacts (compile output, file contents, console, screenshots), not the agent's summary.
   If it's wrong, Opus fixes it or re-delegates with a corrected brief.

How to apply:
- Trivial one-liners (a single obvious edit, a rename already decided) may be done inline — the
  round trip costs more than the work. Delegate whenever the work is more than a couple of edits.
- Batch related edits into **one** subagent rather than spawning several; each spawn starts cold.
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
The source of truth is `Docs/스크립트 관계도 v4 (레이어 구조).canvas`; update the md whenever the canvas changes.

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
