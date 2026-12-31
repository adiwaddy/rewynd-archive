"""Command-line entry point: python -m rewynd_runner [--check]."""

from __future__ import annotations

import argparse
import asyncio
import logging
import signal
import sys

from .config import load_config
from .runner import Runner
from .util import ConfigError, sanitize_log_text
from .validation import require_valid_host


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Run a real Rewynd Engine cloud node")
    parser.add_argument("--check", action="store_true", help="validate environment and exit without launching anything")
    return parser.parse_args()


async def async_main(check: bool) -> int:
    config = load_config()
    require_valid_host(config)
    if check:
        print("Host preflight OK (no Engine/Selkies processes launched; no GPU/match test claimed)")
        print(f"Node: {config.node_id}")
        print(f"Stream endpoint: {config.public_stream_url}")
        print(f"Engine executable: {config.engine_command[0] if config.engine_command else '(not configured)'}")
        return 0

    logging.basicConfig(
        level=getattr(logging, config.log_level, logging.INFO),
        format="%(asctime)s %(levelname)s %(name)s: %(message)s",
    )
    runner = Runner(config)

    def request_stop() -> None:
        runner.stop()

    if sys.platform != "win32":
        for sig in (signal.SIGINT, signal.SIGTERM):
            try:
                asyncio.get_running_loop().add_signal_handler(sig, request_stop)
            except NotImplementedError:
                pass
    await runner.run()
    return 0


def main() -> None:
    args = parse_args()
    try:
        result = asyncio.run(async_main(args.check))
    except KeyboardInterrupt:
        result = 0
    except ConfigError as exc:
        print(f"Configuration error: {exc}", file=sys.stderr)
        result = 2
    except Exception as exc:
        logging.getLogger(__name__).exception("Runner stopped: %s", sanitize_log_text(exc))
        result = 1
    raise SystemExit(result)


if __name__ == "__main__":
    main()
