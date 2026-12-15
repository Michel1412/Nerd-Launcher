#!/usr/bin/env bash
# Teste de lançamento REAL do Minecraft em container, sem GPU: Xvfb + Mesa llvmpipe (OpenGL por software).
# Prepara (baixa/verifica) a versão pedida, inicia o jogo em modo offline e tira screenshots.
# Uso: bash linux/docker/game-launch-test.sh <pacote.tar.gz> <pasta-de-saída> [versão] [loader]
# Defina CACHE=/caminho para reaproveitar downloads entre execuções.
set -euo pipefail
PKG="$(readlink -f "$1")"; OUTDIR="$(readlink -f "$2")"; VERSION="${3:-1.21.1}"; LOADER="${4:-}"
CACHE="${CACHE:-$OUTDIR/game-cache}"; mkdir -p "$OUTDIR" "$CACHE"
docker run --rm -v "$PKG":/pkg.tar.gz:ro -v "$OUTDIR":/out -v "$CACHE":/nerdhome \
  -e VERSION="$VERSION" -e LOADER="$LOADER" ubuntu:22.04 bash -c '
set -e
export DEBIAN_FRONTEND=noninteractive
apt-get update -qq >/dev/null
apt-get install -y -qq --no-install-recommends libx11-6 libice6 libsm6 libfontconfig1 ca-certificates \
  libgl1 libgl1-mesa-dri libglx-mesa0 libxrandr2 libxcursor1 libxi6 libxxf86vm1 libxtst6 libxext6 libxrender1 libxinerama1 \
  xvfb x11-utils imagemagick >/dev/null
mkdir -p /opt && tar -xzf /pkg.tar.gz -C /opt
APP=$(ls -d /opt/nerd-launcher-*-linux-x64)
export NERD_LAUNCHER_HOME=/nerdhome
Xvfb :99 -screen 0 1280x720x24 -nolisten tcp >/tmp/xvfb.log 2>&1 &
export DISPLAY=:99 LIBGL_ALWAYS_SOFTWARE=1
sleep 2
ARGS="--prepare $VERSION --nick NerdLinux --memory 3072 --launch"
[ -n "$LOADER" ] && ARGS="$ARGS --loader $LOADER"
"$APP/nerd-launcher" $ARGS > /out/game-$VERSION${LOADER:+-$LOADER}.log 2>&1 &
PID=$!
for t in 60 120 180; do
  sleep 60
  if ! kill -0 $PID 2>/dev/null; then echo "jogo encerrou antes de ${t}s"; break; fi
  import -window root /out/game-$VERSION${LOADER:+-$LOADER}-${t}s.png && echo "screenshot ${t}s"
done
pkill -f net.minecraft.client.main.Main || true; pkill -f KnotClient || true
sleep 3; kill $PID 2>/dev/null || true
grep -E "^\[(java|classpath|jogo)\]" /out/game-$VERSION${LOADER:+-$LOADER}.log | grep -iE "java|classpath|Setting user|LWJGL|OpenGL|Backend library|Loading Minecraft|Fabric|Sound engine|Created:|Stopping|encerrado" | head -40
'
