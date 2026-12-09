# 프리 듀얼 검증 및 상대 AI 이슈

| 우선순위 | 상태 | 재현과 영향 |
| --- | --- | --- |
| 높음 | 과거 실패 확인 · 현재 재검증 대기 | `TestDuelAiTactics.VerifyUnconfirmedLethalScore`에서 공격력 1800인 스트라토스와 상대 LP 1801/1800을 비교한다. 엔진이 승리를 확인하기 전에 공격력 합계 때문에 평가 점수가 뛰는 경로가 있다. |
| 높음 | 환경 차단 | Windows Unity 6000.3.27f1 배치 Play Mode와 헤드리스 검증이 라이선스 확인 단계에서 코드 198로 종료된다. 실제 렌더링과 듀얼 시작은 확인하지 못했다. `Logs/FreeDuelOnly/play-mode.log`, `Logs/FreeDuelOnly/headless.log`에 기록된다. |
