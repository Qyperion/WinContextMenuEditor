#!/usr/bin/env bash
# Canonical run of the unit and integration tests with readable failure output.
# Usage: scripts/test.sh                          -> full suite
#        scripts/test.sh ClassName [Class2 ...]   -> filtered; accepts FQN or bare class name
# Exit code mirrors dotnet test. On failure prints the end of the run: the failed
# assertions, or the message of a crashed test process, without runtime stack frames.
set -uo pipefail
cd "$(dirname "$0")/.."

projects=(UnitTests IntegrationTests)

resolve_class() {
    local name="$1" file ns
    case "$name" in
        *.*) printf '%s' "$name"; return ;;
    esac
    file=$(grep -rl --include='*.cs' --exclude-dir=obj --exclude-dir=bin -E "class ${name}\b" tests | head -1)
    if [ -n "$file" ]; then
        ns=$(grep -m1 -E '^namespace ' "$file" | sed -E 's/^namespace +([A-Za-z0-9_.]+).*/\1/')
        if [ -n "$ns" ]; then
            printf '%s.%s' "$ns" "$name"
            return
        fi
    fi
    echo "WARN: no class '${name}' found under tests; passing the name through as-is" >&2
    printf '%s' "$name"
}

run_project() {
    local project="$1" proj="tests/$1/$1.csproj" output code
    shift
    echo "== $project"
    scripts/build.sh "$proj" || return $?

    if [ $# -gt 0 ]; then
        output=$(dotnet test --project "$proj" --no-build 2>&1 -- "$@")
    else
        output=$(dotnet test --project "$proj" --no-build 2>&1)
    fi
    code=$?

    if [ $code -eq 0 ]; then
        printf '%s\n' "$output" | grep -E 'Test run summary|total: |succeeded: |skipped: |duration: ' | sed 's/^ *//'
        return 0
    fi

    # 8 is MTP's "zero tests ran"; a crashed test process also reports total 0, with its own exit code.
    if [ $code -eq 8 ]; then
        echo "NO TESTS MATCHED the filter - check the class name(s)"
        return $code
    fi

    echo "TESTS FAILED (exit $code)"
    # A crash prints a stack of some hundred runtime frames after its message; the test's own frames stay.
    printf '%s\n' "$output" | grep -vE '^\s+at (System|Xunit|Microsoft)\.' | tail -60
    return $code
}

classes=()
for c in "$@"; do
    fqn=$(resolve_class "$c")
    [ "$fqn" != "$c" ] && echo "resolved: $c -> $fqn"
    classes+=("$fqn")
done

result=0
for project in "${projects[@]}"; do
    filter_args=()
    for fqn in "${classes[@]}"; do
        # A class of the other project would leave this one without a single test, which counts as a failure.
        case "$fqn" in
            "WinContextMenuEditor.$project."*) ;;
            WinContextMenuEditor.*) continue ;;
        esac
        # "+*" also takes the classes nested in it: a static class may group a matrix of test classes.
        filter_args+=(--filter-class "$fqn" --filter-class "$fqn+*")
    done
    [ ${#classes[@]} -gt 0 ] && [ ${#filter_args[@]} -eq 0 ] && continue

    run_project "$project" "${filter_args[@]}"
    code=$?
    [ $code -ne 0 ] && [ $result -eq 0 ] && result=$code
done
exit $result
