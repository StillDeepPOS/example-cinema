#!/usr/bin/env python3
"""Build and test StillDeep Cinema from a plain clone.

Cross-platform (Windows, Linux, macOS): needs only the .NET SDK of global.json and the
StillDeep packages committed in Core/ (no database, no server).
To RUN the demo: run.cmd or run.sh (hosted demo), see README.md.

    python build.py                 Release build + tests
    python build.py -c Debug        another configuration
    python build.py --no-test       build only
    python build.py --publish-linux publishes the desktop posts for Linux (linux-x64)
"""
from __future__ import annotations

import argparse
import pathlib
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent
SOLUTION = "StillDeep.Examples.Cinema.slnx"
TESTS = ("Tests/StillDeep.Examples.Cinema.Tests", "Tests/StillDeep.Examples.Cinema.Website.Tests")
DESKTOP_POSTS = ("Cinema/BoxOffice", "Cinema/Concession", "Cinema/Kiosk", "Cinema/Usher")


def run(args: list[str]) -> None:
    print("+ " + " ".join(args), flush=True)
    result = subprocess.run(args, cwd=ROOT)
    if result.returncode != 0:
        sys.exit(result.returncode)


def main() -> int:
    parser = argparse.ArgumentParser(description="Build and test StillDeep Cinema.")
    parser.add_argument("-c", "--config", default="Release", help="configuration (default: Release)")
    parser.add_argument("--no-test", action="store_true", help="build only, no tests")
    parser.add_argument("--publish-linux", action="store_true", help="publish the desktop posts for linux-x64")
    args = parser.parse_args()

    run(["dotnet", "build", SOLUTION, "-c", args.config, "--nologo"])

    if not args.no_test:
        for tests in TESTS:
            run(["dotnet", "test", tests, "-c", args.config, "--nologo"])

    if args.publish_linux:
        for project in DESKTOP_POSTS:
            run([
                "dotnet", "publish", project, "-c", args.config,
                "-r", "linux-x64", "--self-contained", "-p:DeskWindows=false",
            ])

    print("\nOK.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
