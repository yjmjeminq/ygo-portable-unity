# GX UI 검수

## 2026-12-16 글꼴과 버튼

Unity 6000.3.27f1과 Windows x64 D3D11에서 검수했다. 로컬 근거는 `Logs/TypeAndButtons20261216/`과 `qa` 아래의 `type-and-buttons-20261216` 폴더에 있다. 원격 저장소에는 소스와 재현 절차를 남겼다.

### 글자와 입력

- `MenuStyleCheck.Run`은 1600×900, 1766×815, 1200×900, 1280×720에서 타이틀, 메뉴, 누름, 포커스, 설정, 상대 목록, 대전 준비, 선후공 결정 8개 상태를 각각 그렸다. 검색 취소 시점, 43% 음량의 음소거 및 복원, 설정 종료 후 원래 선택으로 돌아가기, 코인 취소를 검사했다.
- 모바일 화면은 1766×815 안에 좌우 110px와 하단 41px를 두고 실제 안전 영역 처리 코드에 주입했다. 스크롤 내부와 비활성 버튼을 제외한 최소 높이는 타이틀 98.3px, 메인 93.4px, 설정 88.0px, 상대 89.9px, 대전 준비 89.8px, 코인 취소 95.6px였다. [측정값](qa/metrics/type-and-buttons-20261216/controls.json)은 물리적인 iPhone 터치 크기를 보장하지 않는다.
- 14,887개 카드의 이름·설명과 시범 기호를 합쳐 공백·제어 문자 제외 1,339종을 두 굵기에서 각각 20px로 요청했다. Noto Sans KR 대체 글꼴을 포함해 문자 정보 조회 실패는 0건이었다. 카드별 모든 줄바꿈과 플랫폼별 출력은 전수 검수하지 않았다.
- [수정 전](qa/screenshots/type-and-buttons-20261216/before-text-scale-1600.png)에는 포커스가 1.035배 확대되면서 글자가 흐려졌다. [수정 후](qa/screenshots/type-and-buttons-20261216/win-02_main_menu.png)에는 바탕만 확대한다. 눌림과 포커스 모두 글자의 로컬 배율이 1인지 검사했다. 상태 비교용 이미지는 `qa/recordings/type-and-buttons-20261216/fixed-*`에 있다.

### 동작과 실행본

- `07e0664`에서 듀얼 입력 전체 검사(ScriptErrors=0), 상대 선택과 선후공 결정, 덱 편집 검사가 통과했다. [상세 로그 발췌](qa/metrics/type-and-buttons-20261216/unity-regression.json)에 결과를 구분했다. 최종 `81efdd3`은 버튼과 동작 코드 두 파일 및 검사를 수정했고 4개 해상도, Play Mode, Windows 플레이어에서 다시 확인했다.
- [Play Mode 기록](qa/metrics/type-and-buttons-20261216/release.json)은 격리 프로필에서 수정 중 두 판, `07e0664` 한 판, 최종판 한 판이다. 각 대전은 플레이어 선공으로 4턴에 끝났다. 재시도는 모두 0건이다. 최종판 50162에서 요청 107개를 처리했다. 덱 목록·연관 카드·저장과 재개·진단·테스트 드로우·소환 방식·일시 정지·결과와 턴 복기를 함께 확인했다. 승률 평가에는 사용하지 않는다.
- Windows 배포본과 격리 검사용 실행본은 모두 빌드 경고 0건이며 게임 로직 DLL의 SHA-256이 같다. 별도 저장 프로필에서 타이틀부터 [설정](qa/screenshots/type-and-buttons-20261216/win-02_settings.png), 상대 선택, [덱 편집](qa/screenshots/type-and-buttons-20261216/win-04b_deck_workspace.png), 듀얼까지 7장면을 실행했다. 이전 설치본에만 있는 파일은 0개였다. 검증한 빌드를 `Builds/Windows`에 적용했고 이전 실행본은 `Logs/TypeAndButtons20261216/Final/Windows-before`에 보관했다. 작업 중 생성된 `Logs/TypeAndButtons20261216/Windows-release`와 `Xcode-preview`는 자동 승인 검토에서 삭제가 차단되어 NTFS로 압축했다. 두 임시 폴더는 총 약 1.79GiB를 사용한다.
- `Builds/iOS/TypeAndButtons-20261216/Xcode`를 내보냈다. [iOS 대조](qa/metrics/type-and-buttons-20261216/ios-checked.json)에서 공통 입력 190개와 기존 `Builds/iOS/DuelLab-20261216/CardData.zip`의 필수 데이터 28개 해시가 일치했다. 가로 양방향, 파일 공유 설정과 IL2CPP 포함을 확인했다.
- [iOS 엔진 확인](qa/metrics/type-and-buttons-20261216/abi-ios.json)에서 동봉된 정적 라이브러리에 필요한 함수 26개 중 4개가 빠졌다. 현재 소스는 모두 제공한다. 재빌드 스크립트 구문과 고정 리비전에 적용할 패치 11개를 확인했다. Mac에서 엔진을 다시 빌드하고 Xcode 링크, 서명, 설치와 iPhone 실기기 성능을 검증해야 한다. Android 실기기도 미검증이다.

## 2026-12-16 상대 전략, 덱 진단, 듀얼 복기와 에이스 연출

### 실제 플레이와 기능 검사

- Unity 6000.3.27f1, Windows x64, D3D11에서 실행했다. 코드는 `baa6fa4`, PC 비교 도구는 `a3e6d50`이다. [AI 보고서](AI_REPORT.md)에 대전 조건과 시드별 승패를 분리했다.
- 실제 Unity Play Mode 프리 듀얼을 15회 끝냈다. `play1` 2회, `play-ace` 5회, `play-final` 3회, `review-play` 1회, `review-play2` 2회, `review-play3` 2회다. 테스트 프로필로 덱 편집·저장, 선후공 교대, 연출 및 결과 메뉴를 검사했다. 플레이어 측은 입력을 최소화한 시나리오다. 승률 자료에서는 제외한다.
- 최종판에서 50011 아키는 4턴 77개 요청, 50039 안티노미는 6턴 38개 요청으로 종료했다. 두 판 모두 NPC 후공, 재시도 0건이다. 직전·다음 턴과 결과로 돌아가기를 확인했다. 아키의 마지막 턴은 전투 피해 5,600, NPC LP 지불 1,000, 회복 1,500과 매그놀리아 등장을 따로 표시했다.
- 덱 진단은 프리셋 20개에서 경로와 결과 카드를 확인했다. 사이드 덱으로 옮긴 소재, 덱에 남아야 하는 복사본, 대체 초동, 빠진 경유 카드, 수동 테스트 드로우 보존을 검사했다. 작은 덱 5종은 가능한 패를 직접 열거해 5장·6장 계산과 대조했다. 1200·1280·1600·1766·1950 너비에서 렌더링했고 1766×815에서 경로, 부족 카드 열람, 관련 카드와 복기를 확인했다. 이 화면 검사는 iPhone 실측에 포함하지 않는다.
- 별도 에디터 연출 검사는 캐릭터 17명, 모티브 10종, 단일 등장 51건과 여섯 소환 방식에서 재생·멈춤·탭·생략·그룹·다시 대전·비공개 차단을 검사했다. 연출 검사용 상태를 주입했다. 실제 플레이에서 포착한 아키와 잭의 장면도 따로 보관했다. Windows 결과물에 MP4 파일이 없다.
- `TestDuelAiTactics.RunHeadless`, `AiFixedScenarioRegression.Run` 8/8, `YgoProjectBuilder.VerifyDuelInteractionHeadless`가 통과했다. 터치 영역과 컨트롤러 이동, 엔진 요청, 재시도, 카드 효과, 복기 정보와 비공개 경계를 검사했다. 최종 상호작용 검사에서 스크립트 오류 0건이다.
- 별도 모드 시험 복사본에서 캠페인 180화 로드와 저장, GX 53개 시퀀스·34회 승리·34회 재도전·12개 필드·세 시점 덱을 확인했다. 스토리 전술과 라이딩 검사도 통과했다. 별도의 5D’s 검사에서는 37화 182씬, 네이티브 듀얼 시작 15회, 라이딩 카운터와 필드 진입을 확인했다. 37화 전체를 실제 조작으로 완주한 검사는 남아 있다.

### 실행본과 보존 범위

- 배포용과 격리 프로필용 Windows 빌드 모두 빌드 경고 0건이고 게임 DLL 해시가 일치한다. 격리된 빌드에서 제목·메인 메뉴·설정·상대 선택·덱 목록·덱 편집·듀얼 필드 화면 7장을 캡처했다. 배포본에서 기존 전용 파일 누락 0건, 런타임 코드·플러그인·셰이더 및 그림 입력 195개, 파일 902개와 네이티브 플러그인 일치를 확인했다.
- 현재 경로는 `Builds/Windows/YGOPortable.exe`, 이전 버전은 `Logs/DuelLab20261216/Windows-before/`다. 배포용 `Assembly-CSharp.dll` SHA-256은 `e2da3cd97c367c23728ffe2f972b2151bb4c6a4fcc16cda28f6473e7814623df`다.
- 로컬에서 별도 변경된 `supplementalart.pack`과 `tokenart.pack`을 현재 상태로 사용했다. 이 파일과 사용자 지침, 기존 자동화 기록 변경은 이번 커밋에서 제외했다. 개인 대전이나 세이브는 수집하지 않았다.
- iPhone용 폴더는 `Builds/iOS/DuelLab-20261216/`이다. Unity에서 Xcode 프로젝트를 내보냈다. Windows와 공통 입력 185개의 해시가 일치했고 IL2CPP 소스에 전개·복기·덱 진단·연출 함수가 포함됐다. 가로 방향과 파일 가져오기 설정, `CardData.zip` 646개 항목의 압축 무결성, 카드 데이터 28개의 원본 해시를 확인했다.
- **iOS는 현재 설치할 수 없다.** 내보낸 정적 라이브러리의 심볼 표를 IL2CPP의 네이티브 함수 26개와 대조했다. `YGO_ConfigureStoryGimmick`, `YGO_QueryCardIdentity`, `YGO_MoveDeckCardToTop`, `YGO_RecordStoryShiningDraw` 4개가 빠져 있다. 현재 `NativeEngine/ygoengine.cpp`에는 26개가 모두 구현되어 있다. 로컬 내보내기 폴더에 소스, 패치와 `RebuildEngine.command`를 함께 뒀다. Mac에서 그 폴더를 기준으로 `bash RebuildEngine.command`를 실행하면 ARM64 재빌드 후 26개 심볼과 아키텍처를 검사하고 기존 라이브러리를 백업한 뒤 교체한다. Windows에서 Bash 구문만 검증했다. Mac에서의 빌드, 링크, 서명, IPA 생성과 기기 설치는 미검증이다.

### 남은 실패와 재현

- 전체 모드를 켠 `YgoProjectBuilder.VerifyAllHeadless`는 이전 기준판 `679b18f`와 개발판 모두 두 개의 링크 콤보 기준에서 실패했다. 보관된 파이어월 495 사례는 링크 4, 생아발론 35020은 링크 3, G골렘 35000은 링크 4로 끝났다. 기대한 추가 전개 기준을 낮추지 않았다. 최종 필드의 실제 견제와 후속까지 대조할 필요가 있다. 기본 프리 듀얼에서 통과한 51431 네오템피스트 경로는 이 사례와 입력이 다르다.
- Git 관리 대상 Python 테스트 46개는 통과했다. 로컬의 미추적 테스트까지 자동 탐색하면 47개 중 1개가 실패한다. `test_tagforce_scripts_integrity.py`가 없는 외부 `TagForce_Staged_Assets`를 고정 경로로 사용한다. 원본 테스트를 수정하지 않고 경로만 실행 중 변경해 같은 검사를 프로젝트와 Windows 빌드의 `StreamingAssets/TagForce`에 적용했다. 두 곳 모두 4개 시리즈가 통과했다.
- Android 모듈, macOS와 Xcode, 물리 기기에서의 시험은 이번 환경에 포함되지 않는다. 긴 대전의 최장 판단 시간, 일부 링크 전개, 수동 Sin 필드 교체는 추적을 계속한다.

### 로컬 증거

`qa/metrics/duel-lab-20261216/` 아래의 `report.json`, 대전 묶음별 입력 해시와 집계, `wind-final.log`, `ui-final.log`, `fixed-after-winds/summary.json`, `tracked-tests.log`, `discovery-tests.log`, `baseline-modes.log`, `all-modes3.log`를 참조한다. 화면·연속 프레임·재현 입력은 각각 `qa/screenshots/`, `qa/recordings/`, `qa/replays/` 아래 같은 이름의 폴더에 보관한다. 대용량 빌드와 검증 기록은 로컬에 둔다.

## 2026-12-16 토큰 삽화와 Master 상대 AI

- 덱 레이아웃 검사에서 일반 33개 ID의 기존 32종과 토큰 68개 ID를 조회했다. 소환용 65개는 서로 다른 그림을 사용한다. 이름 변경 전용 2개와 미사용 1개는 별도 집계했다. 1766×815에 토큰 목록을 주입해 작은 이름표와 확대 화면을 캡처했다. 값이 없는 레벨과 구분자를 없앤 뒤 다시 렌더링했다. 모바일 실기기 검증은 남아 있다.
- 첫 고정 시나리오 실행은 기존 엔진 수정 `5e02db5`가 해시 목록에 없어 검사 시작 전에 중단됐다. 기존 호환 DLL과 현재 DLL을 별도 프로젝트에서 실행했을 때 8개씩 모두 통과하고 관측값, 최종 상태, 실시간 응답 수가 일치했다. 필드 교체 검사 4개도 통과했다. 현재 DLL 해시만 추가하고 원본 프로젝트에서 8개를 모두 다시 통과했다. 테스트 입력과 덱 해시는 유지했다.
- 대전 작업이 동시에 실행되던 중 히어로의 윙맨 경로가 한 번 실패했다. 단독 재실행에서 통과했고 선라이저 먼저 소환하는 경로를 명시했다. 최종 병행 검사에서 실제 엔진 초기 전개 3개와 소재 선택, AI 전술, 터치, 컨트롤러, 듀얼 UI를 모두 통과했다. 덱 편집 전용 검사도 통과했다. 첫 실패의 원인이 실행 부하였는지는 확정하지 못했다.
- Unity Play Mode에서 저장 프로필을 분리했다. 보옥수의 첫 실행은 대전 종료 뒤 Windows 임시 디렉터리 잠금으로 검사 프로세스가 실패했다. 자식 프로세스의 작업 위치를 프로젝트 밖의 로그 폴더로 바꾸고 재실행했다. 두 덱 모두 편집, 실행 취소, 저장, 다시 열기와 테스트 드로우를 거쳐 듀얼을 완료했다. 51204는 51회, 51199는 49회 입력 요청을 처리했고 둘 다 3턴 NPC 승리, 재시도 0회였다. 상대편은 스크립트 입력이며 이 결과는 승률 표본에 포함하지 않았다. 재실행 프로세스 종료 코드는 0이다.
- Windows x64 배포 빌드와 QA용 격리 빌드의 경고는 각각 0건이었다. 두 실행본의 `Assembly-CSharp.dll` SHA-256은 `cb3ee935dd1ba3e0a8e9321c667690a8af8e310a3cbcf83c8a2667eb785513d7`로 같다. 게임 코드, 셰이더, DLL, 삽화 등 190개 입력을 대조했다. QA용 플레이어에서 메뉴부터 듀얼까지 서로 다른 7장과 정상 종료를 확인했다. `Builds/Windows`의 기존 파일 중 새 빌드에 빠진 경로는 없었다. 교체 전 폴더는 `Logs/Counterplay20261216/Windows-before`에 보관했다.
- 로컬 증거는 `qa/screenshots/counterplay-20261216`, `qa/metrics/counterplay-20261216`, `qa/replays/counterplay-20261216` 아래에 있다. [성적과 재현 조건](AI_REPORT.md)을 별도로 기록했다.

## 2026-12-16 카드 문서와 개인 그림 검수

- `1523c02`에서 일반 33개, 소환 토큰 65개, 이름 변경 2개, 미사용 1개를 구분했다. 게임 DB와 Lua 스크립트의 생성 카드와 이름 변경 코드, 대조표의 ID와 이름, 연결된 원문과 미러 URL 100쌍의 제목을 대조했다. 중복을 제외한 문서는 82개다. 미러 검색 결과에 나온 표기를 확인했고 나무위키 원문 응답과 그림은 미확인이다. 외부 그림 추가 수는 0개다.
- `Docs/CardArticleIndex.html` 검색과 분류 조건 13개 및 초기화를 모의 DOM으로 검사했다. 브라우저별 화면·링크 전수 접속은 검증하지 않았다. 게임에서 이 표를 읽거나 인터넷을 사용하지 않는다.
- `YgoProjectBuilder.VerifyDeckEditingHeadless`에서 테스트용 PNG와 JPEG, 기존 그림 우선, 숨김 카드, 다른 토큰, 파일 제거 후 복구, ZIP 설치 후 재로딩을 확인했다. `Tools/package_duel_visuals.py`에서 옵션 지정 시 시험용 그림 파일명 4개와 팩 1개를 포함하고 미사용 ID 등 부적합한 파일명·경로 10개를 제외했다. 기본값에서 개인 그림이 제외되고 명시적으로 선택하면 작업 폴더에 저장되는지 임시 폴더에서 확인했다. 팩 없이 개인 그림만 넣은 설치용 ZIP 생성을 막았다.
- `DeckLayoutCheck.Run`은 사용자 경로를 격리했다. 개인 그림이 없는 조건에서 일반 카드 ID 33개에 32개 그림, 토큰으로 분류된 68개에 공통 그림을 확인했다. 같은 ID의 손상된 JPG를 건너뛰고 설치된 정상 JPEG를 읽었다. `Logs/FollowThrough20261216/personal-duplicate.log`, `personal-install.log`, `catalog-layout.log`, `catalog-layout/local-rose-1766.png`가 근거다.
- `1523c02` 및 `68f1bde`에서 Windows x64 배포판과 검수판을 각각 빌드했다. 4회 모두 빌드 경고 0건이었다. 버전별로 실행 코드가 같은 격리된 프로필에서 서로 다른 화면 7장을 저장했다. 두 버전의 덱 목록과 편집 화면은 각각 바이트 단위로 일치했다. 입력 파일 185개와 이전 설치 파일 목록을 대조한 뒤 `68f1bde`를 설치했다. 기록은 `Logs/PersonalArt20261216/`과 `Logs/PersonalArtChecked20261216/` 안의 `release-input.json`, `windows-render.log`, `windows-render/`에 있다. iPhone 및 Android 기기는 미검증이다.

## 2026-12-16 프리 듀얼 후속 수정

### 엔진과 실제 실행본

- 베이스 `407ee67`, Windows x64, Unity 6000.3.27f1. 원본 코어는 `c2e0b697e031d3560c077c9cd2cc76474969dedf`다. `NativeEngine/CMakeLists.txt`가 빌드 디렉터리에 복사한 `operations.cpp`에 공통 패치를 적용한다. 자괴 처리 중 실제 대체 파괴 대상이 있을 때만 이벤트 번호와 무효화 검사를 유지하고 그 시점의 자괴 재검사를 늦춘다. AI의 위험한 필드 교체 회피는 유지한다.
- `python -B NativeEngine/test_field_substitution.py`가 입력을 엔진에 직접 보낸다. 설정은 스크립트로 준비한다. 머시너즈 기어프레임을 Sin 사이버 엔드 드래곤에 장착한 다음 유일한 필드를 Sin 월드로 교체했을 때, 기존 DLL은 6초 제한을 넘겼다. 새 DLL에서 대체 파괴 후 필드 의존 몬스터도 묘지로 이동하고 다음 명령으로 복귀했다. 상대 필드 유지, 미장착, 블랙홀 비교군도 통과했다. 설치한 플레이어의 DLL과 StreamingAssets로 4건을 다시 확인했다. 화면 터치로 재현한 검사는 아니다.
- `python -B NativeEngine/test_chain_limit.py`에서 16연쇄 제한과 동시 강제·선택 유발 18건의 16+2 분할을 확인했다. 카드 스크립트나 덱 내용은 바꾸지 않았다.
- 최종 실행본은 `Builds/Windows/YGOPortable.exe`다. 마지막 빌드 경고 0개, 배포본과 격리 프로필 실행본의 Assembly-CSharp.dll SHA256은 `539766c997e57eae10561ae8bc3c3527156881d068ea0e7eaea04d9a52355f2d`로 같다. 185개 입력 해시를 대조했고 4개 그림 리소스와 새 엔진을 확인했다. 격리 프로필로 메뉴·설정·상대·덱 편집·듀얼 등 서로 다른 화면 7장을 저장하고 정상 종료했다. 기록은 `Logs/FollowRelease20261216`에 있다. 최종 실행본에 포함된 엔진과 데이터로 네 가지 필드 교체 검사를 다시 통과했다.

### 화면과 자동 입력

- `DeckLayoutCheck.Run`의 1766×815 가로 화면에 모의 안전 영역을 적용했다. 46985799 상세, 목록의 그림 분리와 델타 토큰 이름을 확인했다. 전용 인덱스와 다른 인쇄본을 활용할 수 없는 일반 카드 33개 ID에 32개 자체 삽화, 토큰 68개 ID에 공통 결정 그림과 각 카드명을 쓴다. 동일한 ‘태고의 목격자’ 2개 ID는 하나를 공유한다. 인덱스가 있는 모든 파일의 디코딩을 전수 검사한 결과는 아니다.
- 편집기 자동 검사의 이전 판정이 68811206에 반드시 빈 그림이 떠야 한다고 가정해 실패했다. 이 카드는 이제 목록과 상세에서 같은 자체 삽화를 확인한다. 그림 로더를 끈 별도 사례로 이름·효과 유지 및 다음 카드의 표시 복원을 계속 검사한다. `VerifyDeckEditingHeadless`와 `TestDuelAiTactics.RunHeadless` 통과. 코발트 이글과 사이바넷 마이닝 수정 후에도 후자를 다시 통과했다.
- `python -X utf8 Tools/check_free_duel_play.py --decks 50359 --check-deck-editor --summon-mode brief --output Logs/FollowThrough20261216/play-repeat`로 재검사할 수 있다. 삽화 적용 뒤 Play Mode에서 덱 편집과 듀얼을 거쳐 3턴, 69개 프롬프트, 재시도 0회로 종료했다. 이 검사는 보옥수 추가 수정 전이다. 최종 Windows 검사는 위의 별도 실행 기록을 따른다.
- 로컬 증거는 `qa/screenshots/follow-through-20261216`, `qa/metrics/follow-through-20261216`, `qa/replays/follow-through-20261216`에 있다. 단계별 로그와 소스 스냅샷은 `Logs/FollowThrough20261216`에 보관했다. AI 대전 집계와 지연 시간은 AI_REPORT.md에 수록했다.
- Windows PC에서 iOS ARM64 엔진을 빌드할 수 없었다. 이전 libygo_native.a와 Xcode 프로젝트, IPA는 교체하지 않았다. iPhone 실제 화면, 터치, 발열, 판단 시간 및 Android 실기기 검증은 남았다.

## 2026-12-16 iPhone 편집과 연관 검색

- 기준 `858969d`, 수정 `3a8403d`. Unity 6000.3.27f1에서 별도 QA 프로필과 로컬 카드 DB를 사용했다. 기록은 `qa/metrics/phone-deck-20261216.json`, 캡처 11장은 `qa/screenshots/phone-deck-20261216/`, 전체 로그는 `Logs/PhoneDeck20261216/`에 있다.
- `DeckLayoutCheck.Run`의 예시 덱 50162에서 1766×815와 안전 영역 (110, 41, 1546, 774)을 적용했다. 결과의 카드 보유 배지는 수정 후 전체 카드 열람이 가능한 임시 프로필로 확인했다. 레드 데몬즈 드래곤 추천은 123종에서 60종으로 줄었고 스카라이트와 스카레드 데몬이 첫 줄에 들어왔다. 샤이닝 네오스 윙맨 다음은 네오스다. E－이멀전시 콜의 첫 후보 5종은 메인 덱 몬스터다. 11개 기준 카드의 결과를 기록했고 그중 8개는 변경 전 표본도 있다.
- `YgoProjectBuilder.VerifyDeckEditingHeadless`와 `TestSecretShop.Run` 통과. 동명 카드 수량 합산, 사이드 덱 하단 위치, 상세에서 수량 조절, 길게 누르기, 넘기기와 스크롤 구분, 테스트 드로우 수량 잠금, 검색어·정렬·이동 위치 복귀, 키보드 영역과 카드군 검색을 확인했다. 상점의 카드 검색·제작·분해와 저장 검사도 통과했다.
- `python -B -X utf8 Tools/check_free_duel_play.py --decks 50359 --check-deck-editor --summon-mode brief --output Logs/PhoneDeckNext`로 재현한다. 플레이 모드에서 메뉴로 진입해 선택·연관 검색·제거·실행 취소·저장·재열기·테스트 드로우를 확인했다. 추가로 모바일 배치를 강제하여 실제 UI 레이캐스트에 모의 터치를 전달했다. 원래 640×480 화면에서 사이드 덱 하단 여백은 캔버스 기준 6이었다. 편집 후 프리 듀얼은 3턴, 73회 선택 요청, 재시도 0건으로 끝났다.
- 일반 및 전체 모드, iOS C# 컴파일 통과. Windows 배포본과 QA 실행본 게임 DLL이 일치했다. Windows에서 제목부터 듀얼까지 일곱 장면을 캡처했다. iOS와 Windows의 런타임 스크립트 및 셰이더 179개 입력 해시가 일치한다. iOS 내보내기에서 IL2CPP 구현, 가로 방향, 네이티브 플러그인 참조, 분리 ZIP 646개 항목의 무결성 및 원본 데이터 28개 해시를 확인했다.
- 미검증 범위는 Xcode 빌드 및 서명, IPA 설치, 실기기 키보드와 터치·발열·메모리·첫 검색 시간이다. 블랙 로즈 드래곤 / 버스터의 원본 그림은 누락되어 작은 카드에 이름이 표시된다.

## 2026-12-16 덱 목록·편집 화면

- 기준 커밋 `417606a`, 수정 커밋 `fcdcb53`. Unity 6000.3.27f1에서 QA 전용 저장 경로를 사용했다. 실제 사용자 덱과 진행 파일은 수정하지 않았다.
- `YGOPortable.Editor.DeckLayoutCheck.Run`을 Unity 배치 모드와 D3D11로 실행했다. PC 1600×900·1280×720, 터치 레이아웃 1950×900·1200×900을 같은 프리셋으로 비교했다. 24장만 보이던 메인은 40장으로 늘었고 확대 시 기존 8열 검사를 유지했다. 작은 화면에서 카드 종류, 총 장수 앞자리, 튜너 필터가 잘리던 문제를 수정했다. 덱 0개와 빈 덱 생성도 렌더링했다.
- `YGOPortable.Editor.YgoProjectBuilder.VerifyDeckEditingHeadless`에서 모든 덱 검사가 통과했다. 이동·제거·동명 카드 상한·판본·데스티니 표시·변경 분기·저장 기준점과 패드 포커스를 검사했다. 기록은 덱별 현재 편집 세션에서 최대 50회이며 덱을 바꾸거나 목록으로 나가면 초기화한다. 덱 이름, 공통 일러스트 설정, 제작·분해 등 소유 자산 변화는 기록 대상에서 제외했다.
- 첫 검사에서 사이드 카드가 높이 기준 72를 밑돌아 여백을 조정했다. 최종 검사 한 번은 성공 기록 이후 `EditorApplication.Exit`에서 `beforeDecrement > 0` 단언이 남았다. 같은 검사 단독 재실행과 Windows 플레이어에서 재현되지 않았다. 로그는 `Logs/DeckStudio20261216/tests-final.log`와 `tests-repeat.log`에 있다. `TestSecretShop.Run`과 `YgoProjectBuilder.VerifyOpponentSelectionHeadless`도 통과했다.
- `python Tools/check_free_duel_play.py --decks 50359 --check-deck-editor --summon-mode brief --output Logs/DeckRetest`로 새 폴더에 재현할 수 있다. 첫 두 실행에서 검사 코드의 클릭 이벤트 누락과 화면 전환 직후의 입력 시점을 수정했다. 세 번째 플레이 모드 실행에서 메뉴 진입, 확대, 카드 고정, 40장→39장, 취소·다시 실행·복원, 이름 저장·목록 복귀·재열기, 테스트 드로우, 메뉴 복귀를 확인했다. 이 덱으로 이어진 프리 듀얼은 5턴에 종료했고 엔진 재시도는 0회였다. 실제 입력 장치를 대신해 Unity 이벤트와 버튼 위치 검사를 사용했다.
- Windows 일반판과 격리 프로필용 빌드가 각각 경고 0건으로 완료됐다. 두 빌드의 `Assembly-CSharp.dll` SHA-256은 `692454b6ad8892afd0ff8e9308d81a65a1fa5fbfcef9ad1d7fac2f51c4f2095d`다. 격리된 Windows 플레이어에서 덱 목록·편집 포함 서로 다른 7개 화면을 캡처했다. 이전 설치본은 `Logs/DeckStudio20261216/Windows-before`에 보존했다.
- PC 프리 듀얼 전용·전체 모드의 런타임과 에디터, iOS 런타임의 C# 컴파일이 통과했다. iOS 네이티브 빌드, Android 빌드와 두 플랫폼의 실기기 성능은 미검증이다. 로컬 증거 25장은 `qa/screenshots/deck-editor-20261216/`에, 로그 요약과 해시는 `qa/metrics/deck-editor-20261216/`에 보관했다.

## 2026-12-16 에이스 소환과 장기전

Windows x64, Unity 6000.3.27f1, 프로젝트 OCGCore. 배포본은 `b2f49ca`이며 비교 대상은 `04ff991`이다. 이번 검증의 원본 로그는 `Logs/AceRouting20261216/`에 있다. 개인 세이브와 분리한 QA 프로필을 사용했다.

| 검사 | 결과 |
| --- | --- |
| Unity 전술 회귀 | `YGOPortable.Editor.TestDuelAiTactics.RunHeadless` 종료 코드 0. 네이티브 엔진에서 융합과 싱크로 전개 세 가지, 도트스케이퍼의 묘지 발동과 턴 전환 후 재생을 확인했다. 후보 순서 반전, 묘지 봉쇄, 뒷면 정보 차단, 무효화, 필드와 제외 존에 같은 소재가 있을 때의 선택과 링크 존 검사는 별도 조건 테스트다. |
| Unity 프리 듀얼 | 테스트용 플레이어 입력으로 결과 화면까지 도달했다. 중간 버전의 NPC 선공은 51199·50162·51812 순서로 5·9·3턴, 최종 버전의 NPC 후공은 4·4·6턴이었다. 6판 모두 응답 재시도 0건. 수동 플레이 승률과 난이도 평가는 별도로 남는다. |
| 화면 검수 | 최종 실행에서 융합·싱크로·링크의 시작·전환·착지 프레임과 각 대전의 필드·결과 화면을 남겼다. 선라이저와 염마룡 레드 데몬의 이름·공격력·수비력 표기, 마이크로 코더의 사이바넷 컨플릭트 서치를 확인했다. 51812 화면에 플레이어 스타터의 그림 누락과 기본 초상화가 보인다. |
| 컴파일 | 프리 듀얼 전용 및 전체 모드의 런타임·에디터 4종과 iOS C# 런타임이 통과했다. 기기에서 실행하는 iOS와 Android 빌드, 프레임 시간과 발열은 검증하지 않았다. |
| Windows 플레이어 | 배포용, 격리 프로필용 빌드 각각 1004.5 MB, 경고 0개. 런타임 원본과 셰이더 171개의 해시를 대조했다. 두 플레이어의 `Assembly-CSharp.dll` SHA-256은 `e23b0e5c39ac9fdacdd58339c654b8bec740195efe6561307d7659d5221f3f1e`로 동일하다. 격리 플레이어에서 자동 화면 6장과 정상 종료를 확인했다. |
| 설치 | 기존 폴더에만 있던 파일 0개를 확인한 뒤 `Builds/Windows/`를 교체하고 DLL 해시를 다시 확인했다. 이전 버전은 `Logs/AceRouting20261216/Windows-before/`에 있다. 영상 파일을 재도입하지 않았다. |

로컬 증거는 `qa/screenshots/ace-routes-20261216/`, `qa/metrics/ace-routes-20261216.json`, `qa/replays/ace-routes-20261216.jsonl`에 보관한다. 상대의 비공개 정보와 개인 세이브를 배포 파일에 포함하지 않았다. 아래 명령은 이 작업 폴더에서 비어 있는 새 출력 경로를 사용한다.

```powershell
python -B -X utf8 Tools/check_free_duel_play.py --output Logs/AcePlayNext --decks 51199 50162 51812 --capture-summons --summon-mode first --player-first
python -B -X utf8 Tools/run_background_ai.py Logs/AceRouting20261216/holdout.jsonl Logs/AceEvalNext --baseline 04ff991 --jobs 4 --detached-both
python -B -X utf8 Tools/run_background_ai.py Logs/AceRouting20261216/validation.jsonl Logs/AceFixedNext --baseline 04ff991 --jobs 4 --detached-both
```

## 2026-12-16 반복 소환과 일시 정지

Unity 6000.3.27f1, Windows, Direct3D 11. 소환 연출 `b5a07ad`, 메타데이터 `d3295f0`, 자동 캡처 `a6227e3`. 로컬 기록은 `Logs/SummonFollowup20261216/`, 집계는 `qa/metrics/summon-playback-20261216.json`, 대표 화면 18장은 `qa/screenshots/summon-playback-20261216/`에 있다.

| 검사 | 결과 |
| --- | --- |
| Unity Play Mode 프리 듀얼 | 전체 3판(50359·51199·51812), 간략 2판(50359·51079), 처음만 1판(50359)이 모두 종료됐다. 엔진 재시도 0회. 실제 Master 상대를 두고 테스트 플레이어가 주로 턴을 넘기므로 AI 강도 비교에 쓰지 않는다. |
| 상대의 같은 카드 연속 소환 | 최종 검수 `release-test/50359`의 첫 턴에서 정크 스피더가 두 번 등장했다. 첫 소환은 전체 화면, 두 번째는 상단 카드명과 수치로 표시됐다. `first.png`와 `repeat.png`를 비교했다. |
| 네이티브 고정 시나리오 | 조건에 맞는 시작 패와 반복 카드로 구성한 검사 전용 덱에서 두 장을 동시에 펜듈럼 소환한 뒤 둘을 엑시즈 소재로 사용했다. 같은 입력을 처음만·간략 모드로 4쌍 실행했다. 두 장 모두 동일한 칸에 착지했고 가가가 간맨의 위치·표시 형식·소재 2장이 일치했다. 재시도와 남은 위치 예약은 없었다. 일반 대전에서 NPC가 자발적으로 이 콤보를 고른 횟수와 구분한다. |
| UI·조작 | 설정 저장과 재조회, 연출 도중 정지·재개 버튼의 입력 도달과 멈춤 유지, 단일·동시 소환, 뒤집힌 카드, 양 진영, 재대결 초기화, 소재 이동을 확인했다. 간략 배너 상단이 잘리던 문제는 화면 상단 기준으로 고쳤고 1600×900, 1920×864, 1200×900 렌더 결과에서 네 모서리 검사를 통과했다. |
| 회귀 검사 | 연출 6종, 그래픽 사용·미사용 듀얼 상호작용, 상대 선택, 덱 편집, 외부 시각 자료 패키징 2건 통과. 프리 듀얼 전용 및 전체 모드의 런타임·에디터, iOS 대상 런타임 C# 컴파일 통과. 메타데이터 GUID 2,105개가 모두 유효하고 중복이 없다. 덱 JSON의 기존 내용과 Unity 임포트도 확인했다. |
| Windows 실행 | 배포용과 독립 QA 프로필용 빌드 모두 경고 0건. 두 빌드의 게임 DLL SHA-256이 동일했다. 테스트 계정에서 타이틀·메뉴·설정·상대 선택·덱 편집·듀얼의 서로 다른 PNG를 생성하고 정상 종료했다. 사용자 계정으로 실행하지 않았다. 배포 폴더에 MP4는 없으며 소스·셰이더 171개와 빌드 입력의 해시가 일치했다. |

처음 두 검수는 검사 도구의 세션 참조와 중첩 버튼 선택 오류로 중단됐다. 이를 수정한 뒤 `play3`에서 상단 잘림을 발견해 위치를 보정하고 `play4`, `release-test`에서 재검증했다. Windows 숨김 실행은 두 번 모두 같은 검은 프레임을 기록해, 검사용 경로에서만 UI를 임시 카메라에 렌더링했다. `windows-render`에서 6개 화면을 구분했다. 검사 로그의 시간에는 화면 저장과 정지가 포함된다. 모바일 실기기 프레임 시간·발열·터치는 미검증이다.

재실행 시 비어 있는 새 경로를 지정한다.

```powershell
python -B -X utf8 Tools/check_free_duel_play.py --output Logs/SummonFirstNext --decks 50359 --check-summon-modes --capture-summons --summon-mode first
python -B -X utf8 Tools/check_free_duel_play.py --output Logs/SummonBriefNext --decks 50359 51079 --capture-summons --summon-mode brief
```

## 2026-12-15 소환 연출 교체

### 구현과 범위

- 코드 `f0712c7`, Windows Unity 6000.3.27f1. 융합·싱크로·엑시즈·링크·의식·펜듈럼을 셰이더와 UI 메시로 그린다. 기존 카드 데이터와 초상화, 엔진, AI, 덱 레시피는 유지했다. 상승음·착지음은 코드에서 합성한다.
- 로컬 확인 폴더는 `Logs/SummonStudio20261215/`다. 교체 전 `baseline/50359`에서 동영상 11번째 프레임과 타임스탬프 경고를 확인했다. 소스와 이전 Windows 실행 폴더의 영상 및 추출 이미지 8개씩, 소스용 메타 8개, 이전 싱크로 QA 복사본 2개를 Windows 휴지통으로 옮겼다. `removed-media.json`은 대상 목록이다. 이전 보고서의 영상 보존 기록은 교체 전 상태다.
- `UnityEngine.Video`를 쓰던 재생 컴포넌트와 영상 경로 탐색을 제거했다. 이전 ZIP에서 MP4와 지정된 추출 이미지 4종을 제외하며 일반 이미지·효과음·카드 팩은 보존한다. 기존 설치 기기의 개인 저장 폴더, 과거 iOS 아카이브와 외부 ZIP은 수정하지 않았다.

### 검증 결과

| 검증 | 실제 결과 |
| --- | --- |
| 화면과 시점 | `render-sequence.log`에서 6종 전체의 시작·종료 투명도, 중간과 절정의 차이, 같은 시점 재렌더 결과, 일시정지·탭 건너뛰기 및 카드 착지 1회 확인. Direct3D 11에서 1280×720 프레임을 방식별 63장 만들었고, 방식별 63장 모두 내용이 달랐다 |
| 듀얼 UI | `regression.log`와 `regression-no-gpu.log`에서 Direct3D 11과 무그래픽 검사 모두 통과. 융합·싱크로·엑시즈·링크의 실제 엔진 소재 처리, 네이티브 펜듈럼 동시 소환, 컷인 탭, 가려진 카드와 능력치 인계 검사. 스크립트 오류 0 |
| 실제 Play Mode | 격리 프로필에서 중간 빌드 `live` 3판과 `live-final` 6판, 최종 `release` 3판 모두 결과 화면 도달. 엔진 재시도 0건. 최종 51079는 의식 7턴, 50359는 싱크로 3턴, 85052는 링크와 융합 5턴. 자동 대전에서 엑시즈와 펜듈럼 장면은 확보하지 못했다 |
| 빌드 | `standalone.log`의 Windows x64 빌드 1004.5MB, 경고 0. 빌드 시점 소스·셰이더 파일 171개를 다시 대조했다. 배포 어셈블리에서 새 타입과 기존 동영상 코드 제거를 확인했고 `resources.assets` 안에 `YGO/SummonGate`가 있다. 플레이어의 MP4와 이전 추출 이미지 0개. Unity 자체 제공 모듈은 패키지에 남아 있을 수 있다 |
| 별도 검사 | `UnityEngine.VideoModule.dll`을 제외한 프리 듀얼 전용 및 전체 모드 런타임·에디터, iOS 참조 런타임 C# 컴파일 성공. 시각 자료 패키징 단위 검사 2개 통과 |

- 첫 동시 소환 검사에서 준비 시점에 카드가 없었고 다음 검사에서는 두 번째 카드 능력치가 늦었다. 연출과 이동을 같은 시간축으로 합치고 착지를 감속해 기존 0.82 시점 검사에 통과했다. 첫 의식 캡처의 배경 중복과 이름 띠 누락을 수정해 다시 확인했다.
- 자동 대전은 플레이어 입력을 게임의 응답 함수로 넣고 화면을 실제 렌더링한다. 플레이어는 주로 종료와 체인 통과를 선택했다. 영상은 소환 효과와 합성음을 보여 주는 검수용이다. 실제 기기 프레임 시간, 출력 장치별 음질, 터치 실측 및 독립 실행 파일에서의 전체 플레이는 별도 확인 대상이다. 에디터에서 라이선스 토큰 갱신 메시지가 있었으나 검사와 빌드는 성공했다.
- Windows 실행 파일은 `Builds/Windows/YGOPortable.exe`다. 미리보기는 `qa/recordings/Summon-showcase.mp4`로 30fps, 12.6초다. 개별 효과와 카드 정지 화면은 `qa/screenshots/summon-stages/`, 최종 게임 캡처는 그 아래 `live-*`, 수치와 해시는 `qa/metrics/summon-stages-20261215.json`에 있다. 빌드·검수 산출물은 로컬에만 보관한다.

### 재검사

프로젝트 루트에서 실행한다. Play Mode 검사의 결과 폴더는 새 경로를 쓴다. `YGO_SUMMON_SEQUENCE=1`을 주면 검수 도구가 게이트 프레임과 합성음 PCM도 저장한다.

```powershell
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe'
& $editor -batchmode -force-d3d11 -quit -projectPath (Get-Location).Path -executeMethod YGOPortable.Editor.SummonStageCheck.Run -logFile Logs/summon-check.log
& $editor -batchmode -force-d3d11 -quit -projectPath (Get-Location).Path -executeMethod YGOPortable.Editor.YgoProjectBuilder.VerifyDuelInteractionHeadless -logFile Logs/summon-ui.log
python -B -X utf8 Tools/check_free_duel_play.py --capture-summons --output Logs/SummonPlayNext --decks 51079 50359 85052
python -B -X utf8 -m unittest discover -s Tools/tests -p test_package_duel_visuals.py
```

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
