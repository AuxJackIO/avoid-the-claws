#!/usr/bin/env bash
# Headless multi-process network tests.
# Each test launches 1 headless server + N headless client godot processes (see code/dotnet/Testing).
#
# Usage: tools/run_net_tests.sh [options] [test_name ...]
#   -c, --clients N     override client count for every selected test
#   -p, --port N        base UDP port (default 25250, incremented per test)
#   -t, --timeout S     override per-test timeout in seconds
#   -l, --list          list tests and exit
#   -v, --verbose       print full logs of failed tests instead of tails
#       --no-build      skip 'dotnet build'
# Env: GODOT=path to godot (.NET) binary (default: godot)

set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT="${GODOT:-godot}"
LOG_ROOT="$ROOT/.nettest-logs"

clients_override=""
base_port=25250
timeout_override=""
list_only=0
verbose=0
build=1
selected=()

while [[ $# -gt 0 ]]; do
	case "$1" in
		-c|--clients) clients_override="$2"; shift 2 ;;
		-p|--port) base_port="$2"; shift 2 ;;
		-t|--timeout) timeout_override="$2"; shift 2 ;;
		-l|--list) list_only=1; shift ;;
		-v|--verbose) verbose=1; shift ;;
		--no-build) build=0; shift ;;
		-h|--help) sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
		-*) echo "Unknown option: $1" >&2; exit 2 ;;
		*) selected+=("$1"); shift ;;
	esac
done

# Drops godot/C# backtrace lines so failure tails stay readable
strip_noise() {
	grep -vE '^\s+(at:|at |\[[0-9]+\]|C# backtrace|GDScript backtrace)' || true
}

godot_run() {
	"$GODOT" --headless --path "$ROOT" "$@"
}

if [[ $build -eq 1 ]]; then
	echo "==> Building C#"
	if ! dotnet build "$ROOT/AvoidClaws.csproj" -nologo -v q -clp:"ErrorsOnly;NoSummary"; then
		echo "Build failed" >&2
		exit 1
	fi
fi

# Lines: NETTEST|name|clients|minClients|timeout|description
mapfile -t tests < <(godot_run -- --list-tests 2>/dev/null | grep '^NETTEST|' | cut -d'|' -f2-)
if [[ ${#tests[@]} -eq 0 ]]; then
	echo "No tests discovered (is the project built?)" >&2
	exit 1
fi

if [[ $list_only -eq 1 ]]; then
	printf '%-24s %-8s %-8s %s\n' NAME CLIENTS TIMEOUT DESCRIPTION
	for t in "${tests[@]}"; do
		IFS='|' read -r name clients min tmo desc <<<"$t"
		printf '%-24s %-8s %-8s %s\n' "$name" "$clients" "${tmo}s" "$desc"
	done
	exit 0
fi

mkdir -p "$LOG_ROOT"
passed=()
failed=()
port=$base_port
pids=()

cleanup() {
	for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null; done
}
trap 'cleanup; exit 130' INT TERM

for t in "${tests[@]}"; do
	IFS='|' read -r name clients min tmo desc <<<"$t"

	if [[ ${#selected[@]} -gt 0 ]] && [[ ! " ${selected[*]} " == *" $name "* ]]; then
		continue
	fi

	clients="${clients_override:-$clients}"
	tmo="${timeout_override:-$tmo}"
	if (( clients < min )); then
		echo "--- SKIP $name (needs >= $min clients, got $clients)"
		continue
	fi

	dir="$LOG_ROOT/$name"
	rm -rf "$dir"
	mkdir -p "$dir/sync"

	echo "==> $name  (server + $clients client(s), port $port)"
	common=(--test="$name" --clients="$clients" --port="$port" --sync-dir="$dir/sync" --timeout="$tmo")

	pids=()
	roles=()
	godot_run -- "${common[@]}" --role=server >"$dir/server.log" 2>&1 &
	pids+=($!); roles+=(server)
	for ((i = 0; i < clients; i++)); do
		godot_run -- "${common[@]}" --role=client --client-index="$i" >"$dir/client$i.log" 2>&1 &
		pids+=($!); roles+=("client$i")
	done

	# Hard backstop on top of the in-process timeout (engine boot time + slack)
	deadline=$(( SECONDS + ${tmo%.*} + 30 ))
	while (( SECONDS < deadline )); do
		alive=0
		for pid in "${pids[@]}"; do kill -0 "$pid" 2>/dev/null && alive=1; done
		(( alive )) || break
		sleep 0.2
	done

	ok=1
	for idx in "${!pids[@]}"; do
		pid=${pids[$idx]}
		role=${roles[$idx]}
		if kill -0 "$pid" 2>/dev/null; then
			kill -9 "$pid" 2>/dev/null
			wait "$pid" 2>/dev/null
			echo "    $role: KILLED (hard timeout)"
			ok=0
			continue
		fi
		wait "$pid"
		code=$?
		if (( code == 0 )); then
			echo "    $role: pass"
		else
			ok=0
			reason=$(grep -m1 -o 'FAIL: .*' "$dir/$role.log" || echo "exit code $code")
			echo "    $role: ${reason}"
		fi
	done
	pids=()

	if (( ok )); then
		passed+=("$name")
	else
		failed+=("$name")
		for role in "${roles[@]}"; do
			echo "    ---- $role.log ----"
			if (( verbose )); then
				sed 's/^/    | /' "$dir/$role.log"
			elif grep -q 'FAIL: ' "$dir/$role.log"; then
				sed -n '/FAIL: /,$p' "$dir/$role.log" | grep -vE 'ObjectDB instances were leaked|^\s+at: cleanup' | sed 's/^/    | /'
			else
				strip_noise <"$dir/$role.log" | tail -n 15 | sed 's/^/    | /'
			fi
		done
	fi

	port=$(( port + 1 ))
done

echo
echo "==> ${#passed[@]} passed, ${#failed[@]} failed  (logs: $LOG_ROOT)"
for f in "${failed[@]}"; do echo "    FAILED: $f"; done
(( ${#failed[@]} == 0 ))
