#!/usr/bin/env bash
# Native crash report for the Linux smoke test: when Khameleon dies from a signal, the log just stops, so this
# reruns one skin to narrow down where.
#   1. once without -mngwrite, to tell a crash in frame capture from one in drawing or presenting;
#   2. under gdb, printing the native backtrace of every stop on SIGSEGV/SIGABRT (up to three, in case the first
#      is one the .NET runtime handles itself) and the libraries loaded.
# Run from the repository root, inside a virtual display (xvfb-run), after a Release build.
set -u

SKIN="${1:-shapes.skn}"
APP="src/Khameleon/bin/Release/net10.0/Khameleon.dll"
RUN_ARGS=(-skinfile "$SKIN" -runms 6000 -windowed -log 1 -preview)

echo "=== Run without frame capture: $SKIN"
timeout 180 dotnet "$APP" "${RUN_ARGS[@]}"
echo "exit code without capture: $?"
tail -n 15 khameleon.log

echo
echo "=== Run under gdb: $SKIN"
# The .NET runtime uses real-time signals and SIGPIPE internally; pass them through silently.
timeout 600 gdb -batch -nx \
  -ex "set pagination off" \
  -ex "set print thread-events off" \
  -ex "handle SIGPIPE nostop noprint pass" \
  -ex "handle SIGUSR1 nostop noprint pass" \
  -ex "handle SIG34 nostop noprint pass" \
  -ex "handle SIG35 nostop noprint pass" \
  -ex "handle SIG36 nostop noprint pass" \
  -ex "run" \
  -ex "echo \n--- stop 1: crashing thread ---\n" -ex "bt 40" \
  -ex "echo \n--- stop 1: all threads ---\n" -ex "thread apply all bt 12" \
  -ex "continue" \
  -ex "echo \n--- stop 2: crashing thread ---\n" -ex "bt 40" \
  -ex "continue" \
  -ex "echo \n--- stop 3: crashing thread ---\n" -ex "bt 40" \
  -ex "info sharedlibrary" \
  --args dotnet "$APP" "${RUN_ARGS[@]}"
echo "gdb exit code: $?"
exit 0
