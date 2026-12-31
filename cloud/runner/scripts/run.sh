#!/bin/sh
set -eu
ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
cd "$ROOT"
if [ ! -x .venv/bin/python ]; then printf '%s\n' 'Run scripts/setup.sh first.' >&2; exit 1; fi
if [ ! -f .env ]; then printf '%s\n' 'Copy .env.example to .env and configure it first.' >&2; exit 1; fi
exec .venv/bin/python -m rewynd_runner "$@"
