#!/bin/bash
# Проверка без Unity: тесты правил и тексты. Её же запускает GitHub после каждого push.
cd "$(dirname "$0")/../unity/Tools~" || exit 1
command -v dotnet > /dev/null || { echo "Нужен .NET 8: apt-get install -y dotnet-sdk-8.0" >&2; exit 1; }

# Проекты независимы, поэтому идут одновременно.
texts=$(mktemp); trap 'rm -f "$texts"' EXIT
(cd CoreSim && dotnet run -c Release -- loc) > "$texts" 2>&1 & texts_pid=$!
(cd CoreTests && dotnet test --nologo); tests=$?
wait "$texts_pid"; loc=$?

cat "$texts"
[ "$tests" -eq 0 ] && [ "$loc" -eq 0 ]
