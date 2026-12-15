# Agent instructions

Entry point for every coding agent that reads `AGENTS.md` (GPT/Codex, Antigravity, Copilot, Cursor...).
The rules live in the files below, not here: read them, never copy them into this file, so there is one
source of truth. Keep no parallel `GEMINI.md` or other copy beside it.

1. **`CLAUDE.md`** — the project playbook (routing and hard rules). Despite its name it applies to every
   agent; read it at session start. Antigravity inlines it: @[CLAUDE.md](./CLAUDE.md)
2. **`PRINCIPLES.md`** — engineering ground rules; read once before the first change. Its *Working
   context and token efficiency* section applies to you.
3. **`STATUS.md`** (in a mod) — open it first: state, code map, derived facts, decisions, next step.

**Claude-specific parts.** Model tiers (Haiku/Sonnet/Opus), subagents, slash commands and Claude Code
settings in `CLAUDE.md` and `reference/token-efficiency/` are Claude tooling. Apply their intent with your
own tool: delegate bulk reading (decompiled dumps, logs, broad sweeps) to a cheaper sub-agent if you have
one, keep the main context to decisions and evidence, and read `/clear` as "start a fresh session".

**Memory.** Project knowledge goes in the repository, never in your tool's private memory (Codex
memories, Antigravity Knowledge, Gemini `save_memory`, ChatGPT memory).
