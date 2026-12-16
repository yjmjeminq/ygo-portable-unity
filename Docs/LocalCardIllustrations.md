# 카드 보조 삽화 제작 기록

## 2026-12-16 토큰 표시 변경

기존 공통 그림을 쓰던 소환 토큰 65개에 [개별 보조 삽화](TokenIllustrations.md)를 연결했다. 이름 변경 전용 2개는 전용 그림 한 장을 공유하고 이전 데이터의 미사용 1개는 기존 공통 그림을 유지한다. 일반 카드 33개 ID와 사용자 그림 우선순위는 유지한다.

## 2026-12-16 카드별 그림과 문서 대조

[카드 그림 대조표](CardArticleIndex.html)는 게임과 별개로 브라우저에서 열 수 있다. 검색은 로컬에서 동작한다. 일반 카드 33개 ID와 토큰으로 분류된 68개 ID를 게임 이름, 문서 표기, 생성 카드, ID로 찾을 수 있다. 나무위키 본문은 직접 열리지 않아 공개 미러 검색 결과의 제목으로 원문 주소를 구성했다. 문서별 근거는 각 행의 미러 링크로 남겼다. 링크는 문서의 위치를 가리키며 원화의 존재, 동일성, 사용 조건을 확인하지 않았다.

- 일반 카드 33개는 서로 다른 이름 32개다. 태고의 목격자 두 판본은 각각 `54577949`와 `54577951`을 쓴다. 개인 그림은 ID별로 지정한다.
- 소환 토큰 65개는 생성 효과를 가진 카드와 연결했다. 예를 들어 델타 토큰에는 `3129134.png`를 사용한다. 생성 카드 유혹의 Δ의 ID는 `3129133`이다.
- `10000110`과 `10000120`은 메달리온 플래시와 페어리테일의 무답회 등에서 쓰는 이름 변경용 ID다. 이전 데이터에 남은 `9995767`은 미사용이라 다른 카드에 연결하지 않았다.

### 개인 그림 적용

1. 사용할 수 있는 그림을 카드 ID와 같은 이름으로 저장한다. 예를 들어 `46985799.png`다. 확장자는 PNG, JPG, JPEG 중 하나를 쓴다. 같은 ID의 파일은 한 개만 두는 것을 권장한다.
2. Windows에서는 `%USERPROFILE%\AppData\LocalLow\YGOPortable\Yu-Gi-Oh LOTD Portable\DuelVisuals\Illustrations` 바로 아래에 둔다. 게임을 다시 시작하면 반영된다.
3. 기존 그림 또는 같은 카드의 다른 인쇄본이 우선한다. 해당 그림이 없으면 개인 그림을 읽고, 개인 그림도 없으면 자체 삽화나 공통 토큰 그림을 표시한다. 파일을 빼고 게임을 다시 시작하면 이전 표시 방식으로 돌아간다.
4. 전체 그림 ZIP에 개인 그림을 넣으려면 프로젝트 폴더에서 `python Tools/package_duel_visuals.py --include-illustrations`를 실행한다. 이 옵션을 주면 현재 폴더에 `DuelVisuals.zip`이 만들어진다. 기본 명령은 개인 그림을 제외한다. 설치용 ZIP에는 `cardart.pack`이 필요하다. 직접 넣은 그림을 먼저 읽고, 손상되었거나 없으면 같은 ID의 다른 파일과 설치한 ZIP 내부를 확인한다. iPhone 실기기 적용은 미검증이다.

대조표를 열어 명시적으로 문서 링크를 누를 때만 외부 사이트가 열린다. 게임은 문서를 요청하거나 외부 이미지를 가져오지 않는다.

2026-12-16에 내장 ImageGen으로 텍스트만 입력해 네 장을 생성했다. 외부 카드 이미지와 프로젝트 파일을 입력하지 않았다. 결과 PNG를 그대로 보관하고 Unity에서 각 그림의 안쪽 영역을 스프라이트로 읽는다. 카드별 그림이 없을 때 쓰는 독자적인 상징 그림이며 정식 카드 이미지 보유 수에는 넣지 않는다.

## 배치

`Assets/Resources/Duel/LocalMotifs0.png`부터 `LocalMotifs3.png`까지 각 3행 3열이다. 표는 왼쪽 위부터 행 순으로 읽는다. 실제 연결은 `Assets/Scripts/Core/LocalCardIllustrations.cs`에 있다. 토큰은 전용 자료가 없을 때만 공통 그림과 카드 이름을 함께 쓴다. 동일한 카드의 다른 인쇄본이 먼저 발견되면 그 자료를 사용한다.

| 파일 | 첫째 줄 | 둘째 줄 | 셋째 줄 |
| --- | --- | --- | --- |
| LocalMotifs0 | 46985799, 58083496, 51083544 | 85482105, 79621896, 15725501 | 11876803, 미사용, 미사용 |
| LocalMotifs1 | 28904860, 42410161, 55393975 | 81797573, 54171327, 17782288 | 80565021, 24056179, 212652 |
| LocalMotifs2 | 15415552, 17350692, 18905769 | 19438484, 20240828, 42026772 | 43632709, 44857722, 92447211 |
| LocalMotifs3 | 42232157, 48128081, 54577949 / 54577951 | 68811206, 73320394, 81965543 | 89027418, 99267151, 공통 토큰 |

## 원본 입력

### LocalMotifs0.png

생성 파일은 `exec-e5ddaff4-19d4-43e2-926f-46e43d76dfea.png`다.

```text
Create one high-resolution square texture atlas for an original offline fantasy card RPG. An exact edge-to-edge 3 by 3 grid of nine equal SQUARE, fully painted illustrations, row-major. The layout must be square, 1:1, perfectly even thirds on both axes. Absolutely no gutters, frames, borders, dividers, rounded corners, fonts, captions, letters, numbers, watermarks or logos anywhere. Each square is its own vibrant action vignette with an independent background extending all the way to its edges. Do not cross the boundaries. Center the distinct main shape of each motif within its own cell, clear against its surroundings, bold silhouettes for readability at 80px. Style: lush painterly Japanese fantasy illustration with sharp cel highlights, rich deep shadows, luminous rim light and motion accents, high contrast and incredible craftsmanship. No existing characters or identifiable game designs, no people, no card frames. Each motif is new and original.
Top left: a stunning black rose with jet obsidian petals, crimson glowing inner edges and twisting thorn vines erupting in a torrent of pink petals and rose fire, sky blue backlight.
Top middle: two linked comet orbs of equal size, glowing ruby and emerald respectively, with iridescent gold spirals of energy and small angular crystalline shards exploding from a deep indigo sky.
Top right: a wild silver white tiger with striking navy stripes leaping forward through a turquoise glacier, frosted fur and sparkling ice crystals.
Middle left: a mechanical spinning toy made of stacked colorful red and yellow wooden daruma shapes, teal and turquoise wheels spinning, brilliant motion trails in the sky.
Middle center: an ominous pair of curving ivory horns around a pulsing violet crystal in the center of a raging purple storm over black mountains.
Middle right: a crooked silver tree on an outcropping of rock lit by a fierce golden lightning bolt forking into electric blue, storm clouds.
Bottom left: a scarlet spectral striped wild tiger leaping diagonally across a luminous golden crescent moon against a midnight violet starry sky with red silk ribbons.
Bottom middle: a broad luminous star-shaped faceted gemstone floating amid rings of aurora light and tiny cobalt crystals. Deep blue celestial background.
Bottom right: an ancient gilded closed tome levitating above emerald-colored magical mist, teal and green energy rays. Ornamental engravings only, no writing.
This is one single production texture atlas with nine full bleed square cells.
```

### LocalMotifs1.png

생성 파일은 `exec-f5bf1892-07bb-4529-85eb-3f7d048cbd29.png`다.

```text
Create one high-resolution square texture atlas for an original offline fantasy card RPG. An exact edge-to-edge 3 by 3 grid of nine equal SQUARE, fully painted illustrations, row-major. The layout must be square, 1:1, perfectly even thirds on both axes. Absolutely no gutters, frames, borders, dividers, rounded corners, fonts, captions, letters, numbers, watermarks or logos anywhere. Each square is its own vibrant action vignette with an independent background extending all the way to its edges. Do not cross the boundaries. Center the distinct main shape of each motif within its own cell, clear against its surroundings, bold silhouettes for readability at 80px. Style: lush painterly Japanese fantasy illustration with sharp cel highlights, rich deep shadows, luminous rim light and motion accents, high contrast and incredible craftsmanship. No existing characters or identifiable game designs, no people, no card frames. Each motif is new and original.
Top left: a white marble rook chess piece with celestial gold wings under an arc of blue lightning, luminous citadel.
Top middle: an ivory king chess piece with a bright halo hovering high above a purple checkered floor, starlight bursting behind it.
Top right: a white marble knight chess piece in the form of a horse head with a streaming sapphire mane, tropical storm.
Middle left: a floating white pawn chess piece sprouting angel wings with a golden dawn behind.
Middle center: a cracked red chessboard flying apart hit by a bright turquoise electrical discharge.
Middle right: an ornate black bishop chess piece in the center of an expanding ripple in a lake of golden electricity.
Bottom left: a bright green spotlight on a single outstretched crystal chess pawn sliding forward on a dark chessboard, yellow speed streak.
Bottom middle: two translucent luminous blue and red crystal capsules floating over a spiraling checkerboard, shiny and dynamic.
Bottom right: a sinister dark purple scorpion with a bright poisonous green glowing stinger bursting out of the desert sand.
This is one single production texture atlas with nine full bleed square cells, no text.
```

### LocalMotifs2.png

생성 파일은 `exec-1919a679-f4c9-4748-a757-f617f2b26a60.png`다.

```text
Create one high-resolution square texture atlas for an original offline fantasy card RPG. An exact edge-to-edge 3 by 3 grid of nine equal SQUARE, fully painted illustrations, row-major. The layout must be square, 1:1, perfectly even thirds on both axes. Absolutely no gutters, frames, borders, dividers, rounded corners, fonts, captions, letters, numbers, watermarks or logos anywhere. Each square is its own vibrant action vignette with an independent background extending all the way to its edges. Do not cross the boundaries. Center the distinct main shape of each motif within its own cell, clear against its surroundings, bold silhouettes for readability at 80px. Style: lush painterly Japanese fantasy illustration with sharp cel highlights, rich deep shadows, luminous rim light and motion accents, high contrast and incredible craftsmanship. No existing characters or identifiable game designs, no people, no card frames. Each motif is new and original.
Top left: a magnificent golden giant moth with two pairs of wings covered in fine eye-like patterns illuminated against the Milky Way.
Top middle: a fierce spectral blue fire whose center resembles an anguished mask, tongues of orange flame over a dark scorched rocky valley.
Top right: a long and slender plum wyvern diving between two jagged pillars of purple crystal, frosty violet mist.
Middle left: fiery giant black solar eclipse with golden flaming corona above a wild volcanic sea.
Middle center: a tiny white fox in morning light on a green misty hill, delicate sparks of gold.
Middle right: a golden floating armillary sphere and antique dark mage crown against luminous sapphire portals, the inky cosmos warps behind.
Bottom left: a radiant ivory stag with golden branching antlers in a mossy ancient forest with sunbeams and emerald sparks.
Bottom middle: a silver filigree handheld mirror reflecting an enormously bright full moon, moonlit blue flowers, sapphire and silver tones.
Bottom right: a charging black stallion with a long fire-trailing tail charging through sunset dust.
This is one single production texture atlas with nine full bleed square cells, no text.
```

### LocalMotifs3.png

생성 파일은 `exec-e206db33-330c-47a8-9917-ffc7195bca91.png`다.

```text
Create one high-resolution square texture atlas for an original offline fantasy card RPG. An exact edge-to-edge 3 by 3 grid of nine equal SQUARE, fully painted illustrations, row-major. The layout must be square, 1:1, perfectly even thirds on both axes. Absolutely no gutters, frames, borders, dividers, rounded corners, fonts, captions, letters, numbers, watermarks or logos anywhere. Each square is its own vibrant action vignette with an independent background extending all the way to its edges. Do not cross the boundaries. Center the distinct main shape of each motif within its own cell, clear against its surroundings, bold silhouettes for readability at 80px. Style: lush painterly Japanese fantasy illustration with sharp cel highlights, rich deep shadows, luminous rim light and motion accents, high contrast and incredible craftsmanship. No existing characters or identifiable game designs, no people, no card frames. Each motif is new and original.
Top left: a dramatic magic arena with crimson theater curtains pulled back, bright spotlights and golden glitter around an ancient glowing stone platform.
Top middle: two opposing bright streaks of energy, one blue and one rich scarlet, crashing violently together against stars.
Top right: a golden open ancient stone eye on a crumbling carved tablet in a forgotten mountain sanctuary glowing with dawn light.
Middle left: an ancient winged warrior helm made of gold and brass with a flaming red plume gleaming under an intense ray of golden light on snow-capped mountaintops.
Middle center: an ominous black castle with a crimson vortex behind it in a great chasm of abyssal mist, purple and red.
Middle right: a suspicious narrow amber eye reflected in many exploding blue glass shards around a golden pupil, dramatic red lighting.
Bottom left: a pair of theatrical white and black porcelain masks exchanging places in a silver, turquoise and purple spiral, dynamic magical glow.
Bottom middle: five different-colored streaking comet trails (fire, water, wind, light, dark) converging dramatically around a single platinum dragon scale glowing brightly at their center.
Bottom right: three faceted polished mint, gold and purple magical crystals floating in a swirling radiant blue fountain of starlight.
This is one single production texture atlas with nine full bleed square cells, no text.
```
