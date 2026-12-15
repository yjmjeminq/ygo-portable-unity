# GX UI 검수

## 2026-12-15 Master 전개 복구와 종료 판단 검증

- Windows Unity 6000.3.27f1, 로컬 OCGCore, 프로젝트의 한국어 카드 DB와 스크립트를 사용했다. 사용자 프로필과 격리한 복사본에서 Direct3D 11로 Play Mode를 실행했다. 로그의 기준 폴더는 `Logs/MasterLoop20261215/`다.
- `TestDuelAiTactics.RunHeadless`와 `AiFixedScenarioRegression.Run`을 마지막 AI 버전 `78ad957`에서 다시 실행했다. 전술 및 체인, 전투 검사가 통과했고 고정 회귀는 녹화 입력 6개와 네이티브 시나리오 2개가 모두 통과했다. `unity-pain-final.log`, `unity-pain-fixed.log`, `Logs/AiBenchmark/FixedRegressions/20261215-081548-965/`를 참조한다.
- `YgoProjectBuilder`의 듀얼 상호작용, 상대 선택, 덱 편집 검사를 통과했다. 상대 106명, 덱 579개 접근이 확인됐다. 상대 선택 검사에는 전용 초상화 143개, 연결 초상화 6개, 기본 이미지 117개가 보고됐다. `unity-final-interaction.log`, `unity-final-selector.log`, `unity-final-editor.log`에서 확인할 수 있다. 이 세 UI 검사를 `78ad957`에서도 다시 실행해 종료 코드 0을 확인했다. Unity 라이선스 클라이언트의 액세스 토큰 갱신 경고는 있었으나 검사와 종료는 정상적으로 진행됐다.
- 학습 검증 도구의 단위 테스트 11개, NPC 428개 레시피 감사, 프리 듀얼 전용과 전체 모드의 런타임·에디터 컴파일, iOS 참조 어셈블리 기반 런타임 C# 컴파일을 통과했다. 마지막 컴파일은 `78ad957`이다. 앱 패키징과 서명, iPhone 및 Android 실기기 검증은 수행하지 않았다.

### 실제 Unity Play Mode

`Tools/check_free_duel_play.py`는 임시 프로젝트 안에서만 `FreeDuelPlayCheck.cs`를 에디터 코드로 컴파일한다. 선택된 NPC의 난이도, 캐릭터, 에이스, 시대에 맞는 레시피를 실제 매치에서 확인한다. NPC 입력은 게임의 기존 처리 경로가 담당한다. 플레이어 입력은 게임의 응답 처리 함수에 넣는다. 메뉴를 마우스나 터치로 처음부터 조작하는 동선은 별도 검수 대상이다.

| 실행 | 조건 | 관찰 |
| --- | --- | --- |
| `play-verified` | NPC 선공, 플레이어는 주로 종료와 체인 통과 선택 | 쥬다이·료·아스카·유벨·유세이·잭·아키·크로우·키류 및 추가 2덱, 11판 결과 화면 도달. 재시도 0 |
| `play-active` | 푸른 눈 스타터가 Normal AI로 선공 | NPC 후공 5판 모두 결과 도달. 유벨 20턴, 유세이 4턴, 쥬다이 6턴, 50182 덱 8턴, VRAINS 51812 덱 6턴. 재시도 0 |
| `play-reactive` | 유벨 스타터가 Normal AI로 후공 | 순성 51072는 3턴에 결과 도달. 보옥수 51205는 31턴, 베놈 51300은 35턴에서 각각 365초 제한 초과 |
| `play-guarded` | 골렘 보강 후 같은 스타터와 365초 제한 유지 | 51205는 31턴에 플레이어 승리(8000 대 0), 51300은 21턴에 NPC 승리(0 대 6000). 결과 화면과 필드 LP 일치, 재시도 0 |

- 플레이어 승패와 무관하게 게임이 계속 진행되며 결과가 표시되는지를 검사했다. Play Mode는 매회 새 패로 진행했다. 동일 시드의 검증은 네이티브 재생 및 고정 회귀에서 별도로 수행했다. 시간 제한 초과 당시에도 턴이 진행 중이어서 엔진 정지로 분류하지 않았다.
- 유세이 50359의 초회 듀얼은 종료됐지만 Windows Media Foundation에서 싱크로 소환 영상 재생에 실패했다. 원본을 보존하고 로컬 파일을 MP4로 다시 담았다. FFmpeg로 비교한 압축 영상 스트림과 디코딩 프레임의 SHA-256이 각각 원본과 동일했다. `play-recheck`의 50359·50358·50357은 모두 결과까지 도달했다. 50357에서 첫 프레임의 0.017초 경고 1건을 기록했다. 이 미추적 에셋은 로컬에서만 수정했다.
- 실제 필드 캡처에서 유세이의 스타더스트 드래곤 전개, 료의 사이버 드래곤, 유벨의 장기전과 아스카의 결과창 등을 확인했다. 초기에 결과 화면을 바로 저장하면 패널의 최종 LP와 필드 숫자의 감소 애니메이션이 한 프레임에 함께 보였다. 캡처 전에 1초를 기다린 순성전은 양쪽에 동일한 최종 LP가 표시됐다. 기본 스타터의 블랙 로즈 드래곤 / 버스터 그림 누락은 남아 있다.
- `qa/screenshots/master-ai-loop-20261215/`에는 실제 화면 일부, `qa/replays/master-ai-loop-20261215/`에는 재생 입력과 대조 결과, `qa/metrics/master-ai-loop-20261215.json`에는 대전 및 타이밍 수치를 보관했다. 성능 해석과 실험별 대전 수는 `AI_REPORT.md`에 기록했다.

## 2026-12-15 프리 듀얼 NPC 시대 제한과 전술 회귀

Windows Unity 6000.3.27f1의 배치 검사 결과다. 로그 위치는 `Logs/FreeDuel20261215/`다.

| 검사 | 결과 | 로그 |
| --- | --- | --- |
| 상대 선택, 검색과 덱 접근 | 106명 579덱. VRAINS 27명 151덱은 원본과 일치 | unity-opponent.log, unity-collection.log |
| 플레이어 링크 덱으로 GX 상대전 시작·재대전 | NPC 덱 교체, 플레이어 엑스트라 덱 보존, Master 에이스 전달 및 입력 검사 통과 | unity-duel-interaction.log |
| 전술, 체인 및 전투 | Unity 검증 통과. 별도 네이티브 실행기 92/92 | unity-tactics-final.log, ai-diagnostic-7.log |
| 고정 상황 | 8/8. 과거 입력 파일은 그대로 유지하고 현재 프리셋 12개의 순서를 별도 해시로 검증 | unity-fixed-reviewed.log |
| 잭 50160, 아스카 51071 | 각 6개 초동에서 싱크로 5회, 의식 3회. 각 4판에서 재시도·스크립트 오류·상한 종료 0건 | unity-jack.log, unity-asuka.log |
| 5D’s 캠페인 회귀 | 37화 182장면, 네이티브 초동 15건 통과 | unity-5ds.log |

`python -B -X utf8 Tools/audit_free_duel.py`로 덱 ID, 장수, 금지 유형, 스크립트, 에이스와 주요 소재를 점검했다. 428개 모두 통과했다. GX 엑스트라에 싱크로, GX 메인에 펜듈럼, 5D’s 엑스트라에 링크, 5D’s 사이드에 엑시즈를 각각 주입한 네 건은 모두 거부됐다. 발매 연도나 모든 효과의 발동 조건을 증명하는 검사는 아니다. Windows와 iOS 대상 C# 컴파일을 확인했다. 배치 검사는 화면을 렌더링하지 않았다. Play Mode 화면·기기 입력, 설치 패키지 및 모바일 실기기 검증은 남아 있다.

## 과거 GX 화면 검수

## 수정 전후

| 화면 | 캡처에서 확인한 변경 |
| --- | --- |
| 메인 메뉴 | GX 진입 버튼을 강조하고 섬 미리보기와 카드 상점의 위치를 나눴다. |
| GX 필드 | 장소와 목표를 한곳에 모으고 미니맵과 소지 정보를 줄였다. 본관의 지역 안내와 줍기 버튼 사이 간격을 늘렸다. |
| NPC 대화 | 이름표에 캐릭터 색상을 적용하고 본문을 키웠다. 대화가 열려도 화면 크기와 카메라 구도가 유지된다. |
| 스토리 대화 | 대화 도구와 시간 자막의 위치를 분리하고 반투명 대화창을 적용했다. 오토 기본값과 CG 감상 모드는 기존 흐름을 유지한다. |
| 월드맵 | 잠김, 현재 위치, 사건 표식을 구분하고 지역 정보와 이동 버튼에 공통 스킨을 적용했다. |

전후 비교는 `qa/screenshots/gx-before-after.jpg`, 가로형 노치 캡처는 `qa/screenshots/gx-release-touch/04-mobile-safe-area.png`, 보행 연속 프레임은 `qa/recordings/gx-harbor-walk.jpg`에 저장했다.

## 검증 범위

- Unity 백그라운드 렌더에서 16:9와 19.5:9 화면을 확인했다. GX 53시퀀스, 승리 경로 34개, 패배와 재도전 경로 34개, 입력을 잠그는 컷신 19개, 12개 필드 및 시점 전환 3개를 자동 검증했다.
- 항구에서 60Hz 간격으로 입력을 시뮬레이션했다. 보행 중 프레임 변화, 보행 경계, 이동을 멈춘 뒤 방향 유지가 통과했다.
- 에디터에서 가로형 노치 여백, 가상 스틱의 입력 문턱, 다른 손가락 입력 격리, 이동과 손을 뗀 뒤 정지를 확인했다.
- 캠페인 무결성 검사에서 53시퀀스, 필드 12개, 덱 37개와 CG 39개를 확인했다. 고정 듀얼 회귀는 8건 통과했다.
- 기존 AI와 캠페인 데이터를 사용하는 별도 Git 체크아웃에서 `VerifyAllHeadless`, `TestStoryCampaign.Run`, `TestDuelAiTactics.RunHeadless`, `TestStoryTactics.Run`을 통과했다. 초기 전체 검사에서 실패한 링크 전개 두 건은 최종 전체 재실행에서 통과했다.
- 실제 iPhone의 60FPS, 프레임별 메모리와 발열은 측정하지 않았다.

## 아카데미아 자유시간

시범 경기와 아스카의 초반 에피소드를 마치면 필드의 시간 표시와 메뉴에서 일정을 열 수 있다. 일정에서 아침과 방과 후, 저녁을 바꾸고 저녁에는 오시리스 레드 기숙사 앞에서 다음 날까지 쉴 수 있다. 시간 변경은 메인 사건 진행도를 바꾸거나 획득한 일회성 아이템을 다시 생성하지 않는다.

본관 매점에서 멜론빵을 사면 DP와 소지 수량이 함께 저장된다. 아스카와 쥬다이의 대화와 선물은 친밀도에 반영된다. 이미 선물한 날에는 빵을 소모하지 않으며, 휴식 뒤 저장을 다시 열어도 지난 선물에 대한 대사가 나온다.

GX 자동 검증에 일정 변경과 NPC 이동, 구매와 중복 선물 방지, 기숙사 휴식, 저장 재로드, 이전 태그 포스 일정 데이터, 화면 전환 후 주민 불투명도 검사를 추가했다. 16:9과 19.5:9 화면을 숨김 모드에서 렌더링했다. 최신 시각 자료는 `qa/screenshots/gx-campus-release/`에 있다.

새 에셋은 내장 이미지 생성으로 제작했다. 멜론빵은 RGBA 투명 이미지를 356px로 줄였다. 저녁 기숙사에 기존 보행 구역과 카메라를 적용하고 원본 낮 배경도 사용한다.

- `Assets/StreamingAssets/TagForce/GX/Items/campus_melon_bread.png` 프롬프트
  > Create an original inventory sprite for a polished Korean illustrated academy RPG. One fresh round Japanese melon-pan bun, golden honey-brown domed crust with the distinctive shallow diamond cookie scoring, a soft pale base, lightly dusted fine sugar, viewed from a slightly elevated three-quarter angle. Painterly cel-rendered food illustration with clean soft edges and subtle warm highlights, strong readable silhouette at 100 px. Center the entire single bun with a small clear margin. Genuinely transparent alpha background. No plate, no wrapper, no backdrop, no lettering, no branding, no floating particles.
- `Assets/StreamingAssets/TagForce/GX/Maps/spot_red_dorm_evening.png` 프롬프트
  > Lighting and time-of-day edit ONLY for the supplied original 2.5D RPG map. The source is the exact required playable geometry. Preserve the full 16:9 framing, camera, line art, coordinate layout, silhouettes, and pixel positions of every porch beam, step, deck rail, shoreline, tree, courtyard paving and red circular crest. No zoom, crop, camera movement, layout changes, people or new objects. Render the exact scene as coastal blue hour shortly after sundown. Dim amber light should glow from the existing windows and the two existing porch lamps, gently reflecting near the front door. Change the sky and sea to deep blue with a faint soft warm strip on the distant horizon. Keep courtyard walkable surfaces and step edges readable, and preserve the cel-illustrated rendering and details.
