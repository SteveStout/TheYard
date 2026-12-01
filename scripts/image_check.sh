#!/usr/bin/env bash
# image_check.sh [--shed]
#
# Does:      Builds the deploy image from this tree's Dockerfile exactly as the deploy does, runs it, and reads /healthz,
#            /readyz and /api/version from the running container, so a version that builds green in the gate but not as
#            an image, or an image that builds and will not start on its base OS, is found on the machine before the push
#            (ADR: Moving to .NET 11 in four ships, G5; failure-log 11/29: the gate builds the whole tree and the image
#            does not). Prints the build's seconds, the image's size, the seconds from start to ready and the runtime the
#            container names in /api/version's framework. With --shed it also builds samples/theshed/Dockerfile, The
#            Shed's own standalone image, and reads its /healthz.
# Does not:  Push, tag for a registry, or reach a store: the container runs on its own SQLite file, as on a laptop.
#            It needs no root: it runs on whatever daemon the docker CLI's context names (rootless on the box).
# Used by:   whoever ships a version that changes the runtime, the Dockerfile or a package, before the push.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
sha=$(git rev-parse --short=8 HEAD)
tag="theyard-image-check:$sha"
name="theyard-image-check-$sha"
port=${IMAGE_CHECK_PORT:-18080}

cleanup() { docker rm -f "$name" "$name-shed" > /dev/null 2>&1 || true; }
trap cleanup EXIT

started=$SECONDS
# The runtime stage installs curl from Ubuntu's archive. Where this machine cannot reach archive.ubuntu.com (the box
# could not when this was written, as ADR-098 the addendum of 1.0.5.19 also found), the build reads a copy of the
# Dockerfile that points apt at the mirror named here first, so the install still runs on the image's own OS. The
# Dockerfile itself, and so every deploy, is unchanged. IMAGE_CHECK_APT_MIRROR names the mirror; empty means try.
mirror=${IMAGE_CHECK_APT_MIRROR:-}
if [ -z "$mirror" ] && ! curl -fsS --max-time 8 -o /dev/null http://archive.ubuntu.com/ubuntu/; then
  mirror=http://azure.archive.ubuntu.com
fi
dockerfile=Dockerfile
if [ -n "$mirror" ]; then
  dockerfile=$(mktemp)
  trap 'cleanup; rm -f "$dockerfile"' EXIT
  sed "s#^RUN apt-get update#RUN sed -i 's\#http://archive.ubuntu.com\#$mirror\#g; s\#http://security.ubuntu.com\#$mirror\#g' /etc/apt/sources.list.d/ubuntu.sources \&\& apt-get update#" Dockerfile > "$dockerfile"
  grep -q "$mirror" "$dockerfile" || { echo "the Dockerfile's apt line was not found to point at $mirror" >&2; exit 1; }
  echo "archive.ubuntu.com is out of reach here: apt reads $mirror for this build only"
fi
docker build -q -f "$dockerfile" -t "$tag" --build-arg APP_VERSION="check-$sha" --build-arg APP_COMMIT="$sha" . > /dev/null
built=$((SECONDS - started))
size=$(docker image inspect "$tag" --format '{{.Size}}')
echo "image built in ${built}s: $tag, $((size / 1024 / 1024)) MB, base $(docker run --rm --entrypoint cat "$tag" /etc/os-release | sed -n 's/^PRETTY_NAME="\(.*\)"/\1/p')"

# A read is done when the route answers 200; each is given five minutes, which covers the catalogue's first load.
wait_for() {
  local url=$1 deadline=$((SECONDS + 300))
  until curl -fs --max-time 10 -o /dev/null "$url"; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      echo "never answered: $url" >&2
      docker logs --tail 40 "$name" >&2 || true
      exit 1
    fi
    sleep 2
  done
}

cleanup
docker run -d --name "$name" -p "$port:8080" "$tag" > /dev/null
up=$SECONDS
wait_for "http://localhost:$port/healthz"
echo "healthz answered $((SECONDS - up))s after start"
wait_for "http://localhost:$port/readyz"
echo "readyz answered $((SECONDS - up))s after start"
version=$(curl -fsS --max-time 10 "http://localhost:$port/api/version")
echo "api/version: $version"
case "$version" in
  *"\"check-$sha\""*) ;;
  *) echo "the container does not answer the version it was built as" >&2; exit 1 ;;
esac
echo "the container runs on $(jq -r '.framework // "a runtime it does not name"' <<< "$version")"

if [ "${1:-}" = "--shed" ]; then
  docker build -q -t "$tag-shed" samples/theshed > /dev/null
  docker run -d --name "$name-shed" -p "$((port + 1)):8080" "$tag-shed" > /dev/null
  name="$name-shed" wait_for "http://localhost:$((port + 1))/healthz"
  echo "The Shed's own image answers healthz: $(curl -fsS --max-time 10 "http://localhost:$((port + 1))/healthz")"
fi
echo "image check passed in $((SECONDS - started))s"
