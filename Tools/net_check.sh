#!/usr/bin/env bash
# Plays one real online match on this computer: the match server and two copies of the Windows build, AI-driven.
#   bash Tools/net_check.sh [label] [ping ms] [loss percent] [room]
# With room: a private room by code, both press Ready, two matches (the second is a rematch in the same room).
# EXTRA_A adds flags to the first player: EXTRA_A="-netcut 8:6" drops their connection for 6 s, 8 s into the fight;
# EXTRA_A="-crashat 10" closes their app 10 s in, and it is started again and must rejoin.
# Logs: Tools/logs/net_<label>_{server,a,b}.log   Screenshots: Tools/shots/net_<label>/{a,b}
cd "$(dirname "$0")/.." || exit 1
label=${1:-clean}; lag=${2:-0}; loss=${3:-0}
matches=1; roomA=(); roomB=()
[ "$4" = room ] && { matches=2; roomA=(-room create:ABC234); roomB=(-room join:ABC234); }
root=$(pwd -W 2>/dev/null || pwd)
mkdir -p "Tools/shots/net_$label/a" "Tools/shots/net_$label/b" Tools/logs
port=$((7800 + RANDOM % 100))
dotnet build -c Release --nologo -v q DotNet/GameServer > /dev/null || exit 1
dotnet DotNet/GameServer/bin/Release/net9.0/GameServer.dll --port $port --matches $matches > "Tools/logs/net_${label}_server.log" 2>&1 &
server=$!
run() {
  local n=$1 robot=$2; shift 2
  IronClash/Builds/Windows/IronClash.exe -autoplay -connect 127.0.0.1:$port -robot "$robot" -profile "-net$n" "$@" -netlag "$lag" -netloss "$loss" -matches $matches \
    -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -shotdir "$root/Tools/shots/net_$label/$n" -logFile "$root/Tools/logs/net_${label}_$n.log" > /dev/null 2>&1 &
}
run a 0 "${roomA[@]}" $EXTRA_A; a=$!
[ ${#roomB[@]} -gt 0 ] && sleep 8 # the room must exist before the friend types its code
run b 2 "${roomB[@]}"; b=$!
case "$EXTRA_A" in *-crashat*)
  wait $a 2>/dev/null; cp "Tools/logs/net_${label}_a.log" "Tools/logs/net_${label}_a_crashed.log"; grep "Crash at" "Tools/logs/net_${label}_a.log"
  run a 0 -rejoin; a=$!;;
esac
# Give up after four minutes a match (one lasts three at most)
for _ in $(seq $((240 * matches))); do kill -0 $a 2>/dev/null || kill -0 $b 2>/dev/null || break; sleep 1; done
for p in $a $b; do kill -0 $p 2>/dev/null && { echo "client $p did not finish"; kill $p; }; done
for _ in 1 2 3 4 5 6 7 8; do kill -0 $server 2>/dev/null || break; sleep 1; done
kill $server 2>/dev/null
echo "--- server"; cat "Tools/logs/net_${label}_server.log"
for c in a b; do
  echo "--- client $c: exceptions $(grep -c Exception "Tools/logs/net_${label}_$c.log")"
  grep -E "\[AutoPlay\] (Result|Net|Match did|Match left|Room)|\[Net\]" "Tools/logs/net_${label}_$c.log"
done
