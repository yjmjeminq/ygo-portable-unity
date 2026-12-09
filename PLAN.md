# 프리 듀얼과 상대 AI 작업 계획

- 기본 게임 진입점을 프리 듀얼로 제한했다. 새 프로필의 첫 덱 선택은 프리 듀얼 준비 과정으로 유지한다. 전체 모드로 검수할 때는 Unity의 Scripting Define Symbols에 `YGO_ENABLE_OTHER_MODES`를 추가한다.
- 다음 화면 검증은 새 프로필에서 시작 → 스타터 준비 → 프리 듀얼 → 상대 선택 → 선후공 결정 → 첫 엔진 요청 순서로 한다. Unity 배치 라이선스 문제는 [ISSUES.md](ISSUES.md)에 기록했다.
- AI 구현은 기준선 고정과 미확정 킬 가점 회귀부터 시작한다. 판정 순서, 헤드리스 대전 및 가중치 검증은 [AI_REPORT.md](AI_REPORT.md)를 따른다.
