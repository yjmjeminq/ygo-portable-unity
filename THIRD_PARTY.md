# 외부 자료와 제작 도구 기록

## 2026-12-16 소환 토큰 삽화

내장 ImageGen에 텍스트를 입력해 `Assets/Resources/Duel/TokenMotifs0.png`부터 `TokenMotifs4.png`까지 제작했다. [제작 기록](Docs/TokenIllustrations.md)에 프롬프트와 칸별 ID를, [대조표](Docs/CardArticleIndex.html)에 표기 참고용 문서 링크를 기록했다. 공개 미러에서 확인한 명칭과 게임에 포함된 생성 카드의 효과를 참고했다. 위키나 카드의 원본 이미지를 가져오지 않았다. 게임 안에서는 인터넷 연결이 필요 없다.

## 2026-12-16 카드 삽화

- 내장 ImageGen으로 만든 보조 삽화 네 장을 `Assets/Resources/Duel/LocalMotifs0.png`부터 `LocalMotifs3.png`에 담았다. 생성 입력과 카드 배치는 [제작 기록](Docs/LocalCardIllustrations.md)에 있다. 외부 일러스트와 공식 카드 원화의 이용 권한을 이 기록으로 대신할 수 없다.
- 기존 프로젝트 안에 있는 이미지와 사용자가 설치한 카드 데이터가 우선이다. 네트워크 요청 없이 기기에서 선택한다. 이 변경에 외부 이미지 다운로드나 유료 API 호출은 없다.

## 2026-12-16 듀얼 엔진

- 기존 연동 대상인 [ygopro-core](https://github.com/edo9300/ygopro-core/tree/c2e0b697e031d3560c077c9cd2cc76474969dedf)의 빌드용 사본에 `NativeEngine/self_destroy_substitute.patch`를 적용한다. Windows DLL을 다시 빌드했다. 원본 저장소와 카드 Lua 스크립트는 변경하지 않았다.
- 이 문서는 이번 변경 범위의 출처 기록이다. 기존 데이터, 카드, 라이브러리 전반에 대한 배포 권한 검토는 별도 과제로 남아 있다.
