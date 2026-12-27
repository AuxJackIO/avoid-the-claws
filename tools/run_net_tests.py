#!/usr/bin/env python3
"""Headless multi-process network tests.

Each test launches 1 headless server + N headless client godot processes (see code/dotnet/Testing).
"""

import argparse
import os
import re
import shutil
import signal
import subprocess
import sys
import time
from dataclasses import dataclass
from pathlib import Path
from types import FrameType
from typing import NoReturn

ROOT: Path = Path(__file__).resolve().parent.parent
LOG_ROOT: Path = ROOT / ".nettest-logs"
GODOT: str = os.environ.get("GODOT") or "godot"

HARD_TIMEOUT_SLACK_SECONDS: int = 30
POLL_SECONDS: float = 0.2
TAIL_LINES: int = 15

BACKTRACE_NOISE: re.Pattern[str] = re.compile(r"^\s+(at:|at |\[[0-9]+\]|C# backtrace|GDScript backtrace)")
SHUTDOWN_NOISE: re.Pattern[str] = re.compile(r"ObjectDB instances were leaked|^\s+at: cleanup")


@dataclass(frozen=True)
class NetTest:
    """Test metadata, as printed by TestRunner.cs"""

    name: str
    clients: int
    min_clients: int
    timeout: str
    description: str


@dataclass(frozen=True)
class RoleProcess:
    """Running godot process of one test role"""

    role: str
    process: subprocess.Popen[bytes]
    log_path: Path


def say(message: str = "") -> None:
    """Print unbuffered, so progress shows when piped"""
    print(message, flush=True)


def die(message: str, code: int = 1) -> NoReturn:
    """Print error, exit"""
    print(message, file=sys.stderr, flush=True)
    raise SystemExit(code)


def handle_signal(signum: int, frame: FrameType | None) -> NoReturn:
    """Unwind via SystemExit, so running processes get cleaned up"""
    raise SystemExit(130)


def parse_args() -> argparse.Namespace:
    """Parse command line"""
    parser = argparse.ArgumentParser(
        description=__doc__,
        epilog="env: GODOT=path to godot (.NET) binary (default: godot)",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        allow_abbrev=False,
    )
    parser.add_argument("tests", nargs="*", metavar="test_name", help="tests to run (default: all)")
    parser.add_argument("-c", "--clients", type=int, metavar="N", help="override client count for every selected test")
    parser.add_argument("-p", "--port", type=int, default=25250, metavar="N", help="base UDP port, incremented per test (default: %(default)s)")
    parser.add_argument("-t", "--timeout", type=float, metavar="S", help="override per-test timeout in seconds")
    parser.add_argument("-l", "--list", action="store_true", help="list tests and exit")
    parser.add_argument("-v", "--verbose", action="store_true", help="print full logs of failed tests instead of tails")
    parser.add_argument("--no-build", action="store_true", help="skip 'dotnet build'")
    return parser.parse_intermixed_args()


def godot_command(*user_args: str) -> list[str]:
    """Headless godot command line for this project"""
    return [GODOT, "--headless", "--path", str(ROOT), "--", *user_args]


def build() -> None:
    """Build C# project, exit on failure"""
    say("==> Building C#")
    command: list[str] = ["dotnet", "build", str(ROOT / "AvoidClaws.csproj"), "-nologo", "-v", "q", "-clp:ErrorsOnly;NoSummary"]
    if subprocess.run(command).returncode != 0:
        die("Build failed")


def discover_tests() -> list[NetTest]:
    """Ask the game for its tests, exit if none"""
    result: subprocess.CompletedProcess[str] = subprocess.run(
        godot_command("--list-tests"),
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
        encoding="utf-8",
        errors="replace",
    )
    tests: list[NetTest] = []
    for line in result.stdout.splitlines():
        if line.startswith("NETTEST|"):
            _, name, clients, min_clients, timeout, description = line.split("|", 5)
            tests.append(NetTest(name, int(clients), int(min_clients), timeout, description))
    if not tests:
        die("No tests discovered (is the project built?)")
    return tests


def print_tests(tests: list[NetTest]) -> None:
    """Print test table"""
    say(f"{'NAME':<24} {'CLIENTS':<8} {'TIMEOUT':<8} DESCRIPTION")
    for test in tests:
        say(f"{test.name:<24} {test.clients:<8} {test.timeout + 's':<8} {test.description}")


def start_role(role: str, log_dir: Path, user_args: list[str]) -> RoleProcess:
    """Start godot process in its own process group, output goes to its log"""
    log_path: Path = log_dir / f"{role}.log"
    with log_path.open("wb") as log:
        process: subprocess.Popen[bytes] = subprocess.Popen(
            godot_command(*user_args),
            stdin=subprocess.DEVNULL,
            stdout=log,
            stderr=subprocess.STDOUT,
            start_new_session=True,
        )
    return RoleProcess(role, process, log_path)


def kill(running: RoleProcess) -> None:
    """Kill process group and reap it, no-op if already exited"""
    if running.process.poll() is not None:
        return
    try:
        os.killpg(running.process.pid, signal.SIGKILL)
    except ProcessLookupError:
        pass
    running.process.wait()


def read_log(running: RoleProcess) -> list[str]:
    """Log lines of a role"""
    return running.log_path.read_text(encoding="utf-8", errors="replace").splitlines()


def report_role(running: RoleProcess) -> bool:
    """Print result of a role, killing it if still alive. True if passed"""
    code: int | None = running.process.poll()
    if code is None:
        kill(running)
        say(f"    {running.role}: KILLED (hard timeout)")
        return False
    if code == 0:
        say(f"    {running.role}: pass")
        return True

    exit_code: int = code if code > 0 else 128 - code
    reason: str = next((line[line.index("FAIL: "):] for line in read_log(running) if "FAIL: " in line), f"exit code {exit_code}")
    say(f"    {running.role}: {reason}")
    return False


def print_failure_log(running: RoleProcess, verbose: bool) -> None:
    """Print log of a role: everything if verbose, else from the first FAIL, else the tail"""
    lines: list[str] = read_log(running)
    if not verbose:
        first_fail: int | None = next((i for i, line in enumerate(lines) if "FAIL: " in line), None)
        if first_fail is not None:
            lines = [line for line in lines[first_fail:] if not SHUTDOWN_NOISE.search(line)]
        else:
            lines = [line for line in lines if not BACKTRACE_NOISE.search(line)][-TAIL_LINES:]

    say(f"    ---- {running.role}.log ----")
    for line in lines:
        say(f"    | {line}")


def run_test(test: NetTest, clients: int, timeout: str, port: int, verbose: bool) -> bool:
    """Run server + clients of a test, print results. True if every role passed"""
    log_dir: Path = LOG_ROOT / test.name
    if log_dir.exists():
        shutil.rmtree(log_dir)
    sync_dir: Path = log_dir / "sync"
    sync_dir.mkdir(parents=True)

    say(f"==> {test.name}  (server + {clients} client(s), port {port})")
    common: list[str] = [f"--test={test.name}", f"--clients={clients}", f"--port={port}", f"--sync-dir={sync_dir}", f"--timeout={timeout}"]

    roles: list[RoleProcess] = []
    try:
        roles.append(start_role("server", log_dir, [*common, "--role=server"]))
        for index in range(clients):
            roles.append(start_role(f"client{index}", log_dir, [*common, "--role=client", f"--client-index={index}"]))

        deadline: float = time.monotonic() + float(timeout) + HARD_TIMEOUT_SLACK_SECONDS
        while time.monotonic() < deadline and any(running.process.poll() is None for running in roles):
            time.sleep(POLL_SECONDS)

        results: list[bool] = [report_role(running) for running in roles]
    finally:
        for running in roles:
            kill(running)

    if all(results):
        return True
    for running in roles:
        print_failure_log(running, verbose)
    return False


def main() -> int:
    """Build, discover, run selected tests. Returns exit code"""
    signal.signal(signal.SIGINT, handle_signal)
    signal.signal(signal.SIGTERM, handle_signal)
    args: argparse.Namespace = parse_args()

    if not args.no_build:
        build()

    tests: list[NetTest] = discover_tests()
    if args.list:
        print_tests(tests)
        return 0

    unknown: list[str] = sorted(set(args.tests) - {test.name for test in tests})
    if unknown:
        die(f"Unknown test(s): {', '.join(unknown)} (-l lists them)", 2)

    passed: list[str] = []
    failed: list[str] = []
    port: int = args.port
    for test in tests:
        if args.tests and test.name not in args.tests:
            continue

        clients: int = test.clients if args.clients is None else args.clients
        timeout: str = test.timeout if args.timeout is None else f"{args.timeout:g}"
        if clients < test.min_clients:
            say(f"--- SKIP {test.name} (needs >= {test.min_clients} clients, got {clients})")
            continue

        ok: bool = run_test(test, clients, timeout, port, args.verbose)
        (passed if ok else failed).append(test.name)
        port += 1

    say()
    say(f"==> {len(passed)} passed, {len(failed)} failed  (logs: {LOG_ROOT})")
    for name in failed:
        say(f"    FAILED: {name}")
    return 1 if failed else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except FileNotFoundError as error:
        die(f"Not found: {error.filename}")
