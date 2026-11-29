#!/usr/bin/env python3
"""Tracks work intervals across tools, user-wait pauses, permission prompts, notifications, and session end."""

from __future__ import annotations

import argparse
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lib_hygiene as lh  # noqa: E402


def _close_main_and_tools(state: dict, close_ts: float) -> None:
    lh.busy_close(state, "turn", "main", close_ts)
    lh.busy_close_prefix(state, "tool", close_ts)


def main() -> None:
    if lh.is_bg_hygiene():
        sys.exit(0)

    parser = argparse.ArgumentParser(add_help=False)
    parser.add_argument(
        "--event",
        choices=("begin", "end", "permission", "notification", "session_end"),
        required=True,
    )
    args, _ = parser.parse_known_args()

    payload = lh.read_stdin_json()
    # A subagent's own tool calls happen inside its subagent interval, which is already counted.
    if args.event in ("begin", "end", "permission") and payload.get("agent_id"):
        sys.exit(0)

    session_id = str(payload.get("session_id") or "default")
    tool_name = str(payload.get("tool_name") or "")
    key = str(payload.get("tool_use_id") or tool_name or "tool")
    project_root = lh.resolve_project_root(payload.get("cwd"))
    now = time.time()
    flushed_s = 0

    def _update(state: dict) -> dict:
        nonlocal flushed_s
        if args.event == "begin":
            state["last_work_ts"] = now
            if tool_name in lh.USER_WAIT_TOOLS:
                # Waiting for the user to answer/approve: stop counting model work until PostToolUse.
                lh.busy_close(state, "turn", "main", now)
                state["waiting_for_user"] = True
            else:
                state["waiting_for_user"] = False
                state.pop("pending_permission_ts", None)
                lh.busy_open(state, "tool", key, now)
                # Ensure model work in notification-woken turns (no UserPromptSubmit) is also tracked.
                lh.busy_open(state, "turn", "main", now)

        elif args.event == "end":
            state["last_work_ts"] = now
            state.pop("pending_permission_ts", None)
            if tool_name in lh.USER_WAIT_TOOLS:
                state["waiting_for_user"] = False
                lh.busy_open(state, "turn", "main", now)
            else:
                lh.busy_close(state, "tool", key, now)
                if not state.get("waiting_for_user"):
                    lh.busy_open(state, "turn", "main", now)

        elif args.event == "permission":
            state["last_work_ts"] = now
            state["pending_permission_ts"] = now

        elif args.event == "notification":
            ntype = str(payload.get("notification_type") or "")
            if ntype in ("idle_prompt", "elicitation_dialog"):
                close_ts = (
                    min(now, float(state.get("last_work_ts") or now))
                    if ntype == "idle_prompt"
                    else now
                )
                _close_main_and_tools(state, close_ts)
                state["waiting_for_user"] = True
                state["turn_active"] = False
                flushed_s = lh.take_busy_seconds(state)

        elif args.event == "session_end":
            close_ts = min(now, float(state.get("pending_permission_ts") or state.get("last_work_ts") or now))
            _close_main_and_tools(state, close_ts)
            lh.busy_close_prefix(state, "subagent", close_ts)
            state["waiting_for_user"] = False
            state["turn_active"] = False
            state.pop("pending_permission_ts", None)
            flushed_s = lh.take_busy_seconds(state)

        return state

    lh.locked_update_json(lh.session_state_path(session_id), _update)
    if flushed_s > 0:
        lh.flush_busy_to_counters(project_root, flushed_s, now)


if __name__ == "__main__":
    main()
