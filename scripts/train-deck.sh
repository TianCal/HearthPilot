#!/usr/bin/env bash
# Multi-round ExIt fine-tune of one model for one or more decks, then a paired eval against the
# starting checkpoint. Runs on macOS and on Windows under Git Bash.
#
#   scripts/train-deck.sh                                    # defaults below (3 decks, 3 rounds, 4 servers)
#   ROUNDS=1 SEEDS=8 EVAL_SEEDS=8 OUT=data/smoke scripts/train-deck.sh   # quick smoke run
#
# The Python inference server is single-threaded, so throughput comes from running SERVERS server
# processes, each feeding its own rollout process (4 on the RTX 3070 box: ~4,600 games/hour).
#
# Each round: serve the current checkpoint -> self-play rollouts with our side on the $DECK list
# (deck = seed mod count, so the decks get equal games; opponents drawn from the whole pool) -> one
# offline ExIt pass -> best.pt becomes the next round's checkpoint. Earlier rounds' shards are
# replayed with their own collector checkpoint.
# Eval: same seeds, both seats; new checkpoint vs $OPP_CKPT and the starting checkpoint vs $OPP_CKPT,
# paired overall and per deck. Rerunning resumes after the last finished step.
set -euo pipefail
cd "$(dirname "$0")/.."

DECK=${DECK:-主厨德,兹伊萨,穆格萨}
DECKS=${DECKS:-exp/decks-3.json}
INIT=${INIT:-checkpoints/hearthpilot-r12a-eotv3-mild-18k.pt}
OPP_CKPT=${OPP_CKPT:-checkpoints/hearthpilot-v6-3722-baseline.pt}
OUT=${OUT:-data/three}
ROUNDS=${ROUNDS:-3}
SEEDS=${SEEDS:-875}            # per round, split across servers; games = SEEDS * 2 seats * GROUP_K (7000)
GROUP_K=${GROUP_K:-4}
ROLLOUT_K=${ROLLOUT_K:-16}
EVAL_SEEDS=${EVAL_SEEDS:-300}  # eval games per side = EVAL_SEEDS * 2 (spread over the decks)
FIRST_ROLLOUT_SEED=${FIRST_ROLLOUT_SEED:-8100000}  # round r uses FIRST + (r-1)*100000
FIRST_EVAL_SEED=${FIRST_EVAL_SEED:-8900000}        # never overlaps rollout seeds
BASE_PORT=${BASE_PORT:-8766}

if [[ -x .venv/Scripts/python.exe ]]; then
  PY=.venv/Scripts/python.exe; DEVICE=${DEVICE:-cuda}; SERVERS=${SERVERS:-4}; WORKERS=${WORKERS:-6}
else
  PY=.venv/bin/python; DEVICE=${DEVICE:-mps}; SERVERS=${SERVERS:-1}; WORKERS=${WORKERS:-10}
fi
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 PYTHONUNBUFFERED=1
EXE=exp/bin/Release/net10.0/Experiment.dll
SERVER_FLAGS=(--device "$DEVICE" --fast-sampling)
TRAIN_FLAGS=(--device "$DEVICE")
if [[ $DEVICE == cuda ]]; then SERVER_FLAGS+=(--bf16); TRAIN_FLAGS+=(--bf16); fi

server_pids=()
stop_servers() {
  local pid
  for pid in ${server_pids[@]+"${server_pids[@]}"}; do kill "$pid" 2>/dev/null || true; done
  for pid in ${server_pids[@]+"${server_pids[@]}"}; do wait "$pid" 2>/dev/null || true; done
  server_pids=()
}
trap stop_servers EXIT
start_servers() {  # start_servers <log prefix> <ckpt0> [ckpt1]
  stop_servers
  local prefix=$1 i log; shift
  local args=(--ckpt0 "$1"); [[ $# -gt 1 ]] && args+=(--ckpt1 "$2")
  for ((i = 0; i < SERVERS; i++)); do
    $PY exp/autostone_gpu_server.py --port $((BASE_PORT + i)) "${SERVER_FLAGS[@]}" "${args[@]}" >"$prefix-$i.log" 2>&1 &
    server_pids+=($!)
  done
  for ((i = 0; i < SERVERS; i++)); do
    log=$prefix-$i.log
    for _ in $(seq 180); do grep -q '^READY' "$log" 2>/dev/null && break; sleep 1; done
    grep -q '^READY' "$log" || { echo "server $i did not start, see $log" >&2; exit 1; }
  done
}
# fan_out <command> <first seed> <total seeds> <out prefix> [extra key=value...]
# Splits the seed range across the servers, one dotnet process each; outputs <out prefix>-<i>.jsonl.
fan_out() {
  local cmd=$1 first=$2 total=$3 prefix=$4; shift 4
  local per=$(((total + SERVERS - 1) / SERVERS)) pids=() i n s port
  for ((i = 0; i < SERVERS; i++)); do
    s=$((first + i * per)); n=$((total - i * per)); ((n > per)) && n=$per; ((n <= 0)) && break
    port=$((BASE_PORT + i))
    dotnet $EXE "$cmd" model=gpu:127.0.0.1:$port/0 decks="$DECKS" primary_deck="$DECK" \
      first=$s seeds=$n workers="$WORKERS" out="$prefix-$i.jsonl" "${@//PORT/$port}" >"$prefix-$i.log" 2>&1 &
    pids+=($!)
  done
  for i in "${pids[@]}"; do wait "$i" || { echo "$cmd shard failed, see $prefix-*.log" >&2; exit 1; }; done
}

mkdir -p "$OUT"
ckpt=$INIT
pairs=()
for r in $(seq "$ROUNDS"); do
  dir=$OUT/round-$r
  mkdir -p "$dir/rollouts"
  if [[ ! -f $dir/exit/best.pt ]]; then
    if [[ ! -f $dir/rollouts.done ]]; then
      echo "[round $r] $(date '+%F %T') rollouts: $((SEEDS * 2 * GROUP_K)) games with $ckpt on $SERVERS servers"
      rm -f "$dir"/rollouts/rollout-*.jsonl
      start_servers "$dir/server" "$ckpt"
      fan_out autostone-rollout $((FIRST_ROLLOUT_SEED + (r - 1) * 100000)) "$SEEDS" "$dir/rollouts/rollout-r$r" \
        opp_model=self group_k="$GROUP_K" rollout_k="$ROLLOUT_K" search_mode=gumbel
      stop_servers
      tail -qn1 "$dir"/rollouts/rollout-r$r-*.log
      touch "$dir/rollouts.done"
    fi
    echo "[round $r] $(date '+%F %T') ExIt training from $ckpt"
    $PY exp/train_autostone.py exit --init "$ckpt" --anchor "$INIT" \
      --offline-pairs ${pairs[@]+"${pairs[@]}"} "$dir/rollouts=$ckpt" --out "$dir/exit" \
      --iterations 1 --mask-eot-dead-features --eot-mask-version 3 "${TRAIN_FLAGS[@]}" 2>&1 | tee "$dir/train.log"
  fi
  pairs+=("$dir/rollouts=$ckpt")
  ckpt=$dir/exit/best.pt
done

duel() {  # duel <name> <ckpt>
  [[ -s $OUT/eval-$1.jsonl ]] && return
  echo "[eval] $(date '+%F %T') $1: $2 on $DECK vs $OPP_CKPT, $((EVAL_SEEDS * 2)) games"
  mkdir -p "$OUT/eval-$1"
  start_servers "$OUT/eval-$1/server" "$2" "$OPP_CKPT"
  fan_out autostone-duel "$FIRST_EVAL_SEED" "$EVAL_SEEDS" "$OUT/eval-$1/duel" \
    opp_model=gpu:127.0.0.1:PORT/1 search_mode=beam_ev lethal_ms=0
  stop_servers
  cat "$OUT/eval-$1"/duel-*.jsonl >"$OUT/eval-$1.jsonl"
}
duel base "$INIT"
duel "r$ROUNDS" "$ckpt"
{
  echo "== all decks"
  $PY exp/eval_autostone.py --analyze-only "$OUT/eval-r$ROUNDS.jsonl" --baseline "$OUT/eval-base.jsonl"
  IFS=, read -ra deck_list <<<"$DECK"
  if ((${#deck_list[@]} > 1)); then
    for d in "${deck_list[@]}"; do
      for side in base "r$ROUNDS"; do
        $PY -c 'import json,sys
for line in open(sys.argv[1], encoding="utf-8"):
    if line.strip() and json.loads(line)["Primary"] == sys.argv[2]: sys.stdout.write(line)' \
          "$OUT/eval-$side.jsonl" "$d" >"$OUT/eval-$side-$d.jsonl"
      done
      echo "== $d"
      $PY exp/eval_autostone.py --analyze-only "$OUT/eval-r$ROUNDS-$d.jsonl" --baseline "$OUT/eval-base-$d.jsonl"
    done
  fi
} 2>&1 | tee "$OUT/eval-summary.txt"
echo "final checkpoint: $ckpt"
