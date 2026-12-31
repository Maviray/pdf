# Release 0.14.1: A Claude Code plugin

**Status:** in progress, updated 2026-12-31.

Release 0.14.1 changes nothing in the API. It adds a public plugin for Claude Code, whose skill tells an agent how to use the library: what to set up, a whole invoice to start from, the rules that surprise a new user, and a page for each area. It also carries the fix for the dark line around transparent PNGs, which was made as the first work item of [0.15.0](../0.15.0/README.md). The release leaves `develop` before the rest of 0.15.0 is merged. Work items are GitHub issues in the milestone [v0.14.1](https://github.com/Maviray/pdf/milestone/16).

| Work item | Scope | Status |
| --- | --- | --- |
| [#264](https://github.com/Maviray/pdf/issues/264) P5.1 | The dark line around transparent PNGs | Merged, 2026-12-31, in [#273](https://github.com/Maviray/pdf/pull/273) as `aec0cae`. Its CI runs, design, plan and log are in [0.15.0's folder](../0.15.0/README.md) |
| [#274](https://github.com/Maviray/pdf/issues/274) | The Claude Code plugin | Built, 2026-12-31. Design: [Claude Code plugin](specs/2026-12-31-claude-code-plugin-design.md). Plan: [issue 274](plans/2026-12-31-issue-274-claude-code-plugin.md). Log: [issue 274](execution-logs/2026-12-31-issue-274-claude-code-plugin.md) |

## After the release

- A pull request into `develop` of [Maviray/claude-plugins](https://github.com/Maviray/claude-plugins) lists the plugin there, as SK-12 says.

## Layout

- `specs/`: designs for this release.
- `plans/`: the steps for each work item.
- `execution-logs/`: what happened when a plan was carried out.
