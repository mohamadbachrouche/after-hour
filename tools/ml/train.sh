#!/bin/bash
# Starts a training run against the built training app. Keeps the Mac awake while it runs.
#   tools/ml/train.sh partner [run-id]      partner learns, vampires scripted (do this first)
#   tools/ml/train.sh vampire [run-id]      vampire team (MA-POCA) learns, partner scripted
#   add --resume to continue a run, --check for a 20k-step test run in a temp folder (setup check, not training)
# Env: AH_NUM_ENVS (game copies, default 3), AH_START_WAVES (default 1-30, every real run starts at wave 1),
#      AH_INFER (e.g. partner: a trained model from the MLModels asset plays that role), AH_MAX_STEPS (override),
#      AH_CONFIG (another trainer config, e.g. ml/config/partner_rl.yaml), AH_INFER_SHARE (e.g. 0.5: inferred roles use
#      their model in half of the arenas), AH_ORDERS=1 (the bot player gives the partner random F/G/H orders). Option --init=<run-id> starts from that run's weights.
# Results: ml/results/<run-id>/ (git-ignored), TensorBoard: tensorboard --logdir ml/results
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ML_HOME="${AH_ML_HOME:-$HOME/.afterhour-ml}"
LEARN="$ML_HOME/venv/bin/mlagents-learn"
APP="${AH_APP:-$ROOT/Builds/Training/AfterHourTraining.app}"
ROLE="$1"; shift || true
case "$ROLE" in
  partner) WAVES="${AH_START_WAVES:-1-30}" ;;
  vampire) WAVES="${AH_START_WAVES:-1-30}" ;;
  *) echo "usage: tools/ml/train.sh partner|vampire [run-id] [--resume|--check]"; exit 1 ;;
esac
RUN="${ROLE}_$(date +%Y%m%d_%H%M)"; EXTRA=(); CHECK=0
for a in "$@"; do
  case "$a" in
    --resume) EXTRA+=(--resume) ;;
    --init=*) EXTRA+=(--initialize-from="${a#--init=}") ;;   # start from another run's weights
    --check) CHECK=1 ;;
    *) RUN="$a" ;;
  esac
done
[ -x "$LEARN" ] || { echo "Python env missing: run tools/ml/setup_env.sh"; exit 1; }
[ -d "$APP" ] || { echo "Training app missing: run tools/ml/build_training.sh"; exit 1; }
cd "$ROOT"   # relative paths in the configs (demo_path) are relative to the repo root
CFG="${AH_CONFIG:-$ROOT/ml/config/$ROLE.yaml}"; RESULTS="$ROOT/ml/results"
if [ -n "$AH_MAX_STEPS" ] && [ $CHECK = 0 ]; then
  TMPC="$(mktemp -d)"; sed "s/max_steps: [0-9]*/max_steps: $AH_MAX_STEPS/" "$CFG" > "$TMPC/$ROLE.yaml"; CFG="$TMPC/$ROLE.yaml"
fi
ENVARGS=(-afterhourTrain "$ROLE" -afterhourStartWaves "$WAVES")
[ -n "$AH_INFER" ] && ENVARGS+=(-afterhourInfer "$AH_INFER")
[ -n "$AH_INFER_SHARE" ] && ENVARGS+=(-afterhourInferShare "$AH_INFER_SHARE")
[ "$ROLE" = vampire ] && ENVARGS+=(-afterhourMaxVampireAgents "${AH_MAX_VAMPIRES:-60}")
[ "$AH_ORDERS" = 1 ] && ENVARGS+=(-afterhourOrders)
if [ $CHECK = 1 ]; then
  TMP="$(mktemp -d)"; sed 's/max_steps: [0-9]*/max_steps: 20000/' "$CFG" > "$TMP/$ROLE.yaml"
  CFG="$TMP/$ROLE.yaml"; RESULTS="$TMP/results"; RUN="check_$ROLE"; EXTRA+=(--force)
fi
echo "Training $ROLE: run $RUN, start waves $WAVES, infer ${AH_INFER:-none}, ${AH_NUM_ENVS:-3} game copies, results in $RESULTS"
PYTHONUNBUFFERED=1 caffeinate -i "$LEARN" "$CFG" --env="$APP" --no-graphics --num-envs="${AH_NUM_ENVS:-3}" \
  --run-id="$RUN" --results-dir="$RESULTS" --base-port="${AH_BASE_PORT:-5005}" "${EXTRA[@]}" \
  --env-args "${ENVARGS[@]}"
[ $CHECK = 1 ] && { grep -h "Step:" "$RESULTS/$RUN/run_logs/"*.log 2>/dev/null | tail -1; echo "Check done (results in $TMP, not kept)."; }
exit 0
