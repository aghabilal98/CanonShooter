#!/bin/bash
# Offline Roslyn compile check, one assembly at a time (see Tools/compile_check.py for what it does).
# Usage: Tools/compile_check.sh          every assembly as the editor sees it
#        Tools/compile_check.sh webgl    the runtime assemblies as a WebGL player, once per portal define
# EXTRA_DEFINES=FOO;BAR adds defines to every pass.
exec python "$(dirname "$0")/compile_check.py" "$@"
