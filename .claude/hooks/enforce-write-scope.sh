#!/usr/bin/env bash
# 서브에이전트 쓰기 범위 강제 (PreToolUse: Write|Edit|MultiEdit|NotebookEdit)
#
# 사용법: enforce-write-scope.sh <에이전트이름> <허용패턴> [허용패턴...]
#   허용패턴은 저장소 루트 기준 bash glob. `*`는 `/`를 넘어 하위 경로까지 매칭한다.
#   `!`로 시작하는 패턴은 제외(차단) 패턴이며 허용 패턴보다 먼저 검사한다.
#   예) enforce-write-scope.sh architect 'docs/*'
#       enforce-write-scope.sh unity-client 'unity/*' '!unity/*/Assets/Plugins/*'
#
# 입력: stdin으로 훅 JSON (tool_name, tool_input.file_path | tool_input.notebook_path)
# 차단: exit 2 + stderr 메시지 (Claude에게 사유가 전달됨)
set -euo pipefail

agent="${1:?에이전트 이름 필요}"
shift

root="${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null || pwd)}"
root="$(realpath -m "$root")"

input="$(cat)"
target="$(jq -r '.tool_input.file_path // .tool_input.notebook_path // empty' <<<"$input")"

# 경로가 없는 도구 호출이면 판단하지 않는다
[[ -z "$target" ]] && exit 0

[[ "$target" != /* ]] && target="$root/$target"
abs="$(realpath -m "$target")"   # ../ 우회 방지

# 세션 임시 폴더(스크래치패드)는 분석용 산출물 위치이므로 허용
if [[ "$abs" == /tmp/claude-"$(id -u)"/* ]]; then
  exit 0
fi

if [[ "$abs" != "$root"/* ]]; then
  echo "[쓰기 범위] ${agent}: 저장소 밖 경로는 수정할 수 없습니다: $abs" >&2
  exit 2
fi

rel="${abs#"$root"/}"

# 1) 제외 패턴 우선
for pattern in "$@"; do
  if [[ "$pattern" == !* ]]; then
    deny="${pattern#!}"
    # shellcheck disable=SC2053  # 패턴 매칭 의도
    if [[ "$rel" == $deny ]]; then
      {
        echo "[쓰기 범위] ${agent} 에이전트는 '${rel}'을(를) 수정할 수 없습니다 (제외 영역: ${deny})."
        echo "다른 영역 변경이 필요하면 직접 수정하지 말고 보고서에 '다른 에이전트에게 요청할 것'으로 적으세요."
      } >&2
      exit 2
    fi
  fi
done

# 2) 허용 패턴
for pattern in "$@"; do
  [[ "$pattern" == !* ]] && continue
  # shellcheck disable=SC2053
  if [[ "$rel" == $pattern ]]; then
    exit 0
  fi
done

{
  echo "[쓰기 범위] ${agent} 에이전트는 '${rel}'을(를) 수정할 수 없습니다."
  echo "허용 범위: $*"
  echo "다른 영역 변경이 필요하면 직접 수정하지 말고 보고서에 '다른 에이전트에게 요청할 것'으로 적으세요."
} >&2
exit 2
