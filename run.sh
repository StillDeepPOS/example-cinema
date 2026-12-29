#!/bin/sh
# StillDeep Cinema on Linux or macOS: builds one program and starts it against the hosted demo
# (demo/demo-identity.enc). Needs only the .NET SDK of global.json; Linux needs OpenSSL 3.5 or later (ML-KEM, ML-DSA).
#
#   ./run.sh [box-office|concession|kiosk|usher|website|all] [--lang en]     box-office without a name
set -e
cd "$(dirname "$0")"
program=box-office
case "${1:-}" in
    ''|-*) ;;
    *) program=$1; shift ;;
esac
case "$program" in
    box-office) projects=BoxOffice ;;
    concession) projects=Concession ;;
    kiosk) projects=Kiosk ;;
    usher) projects=Usher ;;
    website) projects=Website ;;
    all) projects="BoxOffice Concession Kiosk Usher Website" ;;
    *) echo "Unknown program: $program (box-office, concession, kiosk, usher, website, all)" >&2; exit 2 ;;
esac
if ! dotnet --version >/dev/null 2>&1; then
    cat >&2 <<'MISSING'
The .NET SDK of global.json is not installed. On Ubuntu 26.04:

    sudo add-apt-repository -y ppa:dotnet/backports
    sudo apt update && sudo apt install -y dotnet-sdk-11.0

Elsewhere: https://dotnet.microsoft.com/download/dotnet/11.0
MISSING
    exit 127
fi
for project in $projects; do
    echo "Building $project (the first build downloads its packages and takes a few minutes)..."
    dotnet build "Cinema/$project" -c Debug --nologo -v q -tl:off -clp:ErrorsOnly
done
case "$projects" in *Website*) echo "Website: http://localhost:5290" ;; esac
if [ "$program" != all ]; then
    exec dotnet run --no-build --project "Cinema/$projects" -c Debug -- "$@"
fi
pids=
trap 'kill $pids 2>/dev/null' INT TERM
for project in $projects; do
    dotnet run --no-build --project "Cinema/$project" -c Debug -- "$@" &
    pids="$pids $!"
done
echo "All programs are starting; Ctrl+C closes them."
wait
