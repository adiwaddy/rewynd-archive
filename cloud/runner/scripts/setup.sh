#!/bin/sh
set -eu
ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
cd "$ROOT"
PYTHON=${PYTHON:-python3}
"$PYTHON" -m venv .venv
.venv/bin/python -m pip install --upgrade pip
.venv/bin/python -m pip install -e "$ROOT"
if [ ! -f .env ]; then cp .env.example .env; fi
printf '%s\n' 'Install a Linux Selkies build (https://docs.selkies.io/main/native/), set SELKIES_EXECUTABLE and the Wine Engine command in .env.'
