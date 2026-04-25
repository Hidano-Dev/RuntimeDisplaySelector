#!/bin/bash
# Batch runner for kiro spec tasks
# Usage: ./run-tasks.sh <feature-name> <task_id1> <task_title1> <task_id2> <task_title2> ...
# Output logged to .kiro/run-tasks.log

FEATURE="$1"
shift

LOG=".kiro/run-tasks.log"

echo "=== Start: $FEATURE at $(date -u +%Y-%m-%dT%H:%M:%SZ) ===" >> "$LOG"

while [ $# -ge 2 ]; do
  TASK_ID="$1"
  TASK_TITLE="$2"
  shift 2

  FULL="$TASK_ID $TASK_TITLE"
  echo ">>> Running: $FULL at $(date -u +%H:%M:%S)" >> "$LOG"

  PROMPT="Execute only this single task ($FULL) according to the instructions in CLAUDE.md and the spec documents in .kiro/specs/$FEATURE/ (requirements.md, design.md, tasks.md). Before starting, output the task name. After completing the task, run UnityTestRunner to verify the result. If any file changes exist, run git add -A and then commit. The commit title must be the task name '$FULL' as-is. Use a multi-line commit message with git commit -m 'title' -m 'body'. Finally, output only OK or FAIL. tasks.txt is a user-managed file and must not be modified. After outputting OK or FAIL, complete the session without waiting for user input."

  OUTFILE="/tmp/rtlog_$$_${TASK_ID//./_}.log"
  unset CLAUDECODE && echo "" | claude -p "$PROMPT" --max-turns 180 --enable-auto-mode --verbose > "$OUTFILE" 2>&1

  RESULT=$(grep -oE '^(OK|FAIL)$' "$OUTFILE" | tail -1)
  if [ -z "$RESULT" ]; then RESULT=$(grep -oE '(OK|FAIL)' "$OUTFILE" | tail -1); fi
  if [ -z "$RESULT" ]; then RESULT="UNKNOWN"; fi
  echo "    Result: $RESULT" >> "$LOG"

  if [ "$RESULT" = "FAIL" ] || [ "$RESULT" = "UNKNOWN" ]; then
    echo "!!! Task failed. Stopping batch." >> "$LOG"
    exit 1
  fi
done

echo "=== End: $FEATURE at $(date -u +%Y-%m-%dT%H:%M:%SZ) ===" >> "$LOG"
