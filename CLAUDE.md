# PuzzleBox

이미지로 만드는 퍼즐 게임 모음. C#, .NET 8. 기획: doc/퍼즐게임_기획서.md

## 구조

- PuzzleBox.Core (net8.0): 공용 엔진, UI 무관. Imaging/BlockQuantizer(블럭 퍼즐용 색 양자화: 영역 평균 축소 → 양방향 필터 → 대비·채도 → K-평균, 디더링 없음. _incoming/block_puzzle_stage_pre_extraction_guide.md), IPuzzleMode, 퍼즐/진행 모델, 격자, SeededRandom, 암호화 저장(.pzbx), 진행 파일(.pzsave)
- PuzzleBox.Gui (net8.0-windows, WinForms): 공용 화면 계약(IPuzzleModule, IPuzzlePage), 테마, 공용 부품
  - Play/: PlayPageBase(공용 플레이 화면), ZoomPanView(확대·이동), ZoomFrame + ZoomBar(모든 판 확대·축소: 판 오른쪽 위 －/배율/＋/맞춤/비율 고정, 보기 메뉴 Ctrl++ · Ctrl+- · Ctrl+0. 판 안에 IZoomView가 있으면 그 확대를, 없으면 판을 키워 스크롤), PlaySettingsBar(화면 맨 위 판 설정 줄 + 새 퍼즐 버튼), ImageStyleControls(그림 방식 원본/양자화 고르기)
  - Board/: TileBoardView(격자 타일 판), BoardPageBase(격자 퍼즐 화면, PlayPageBase 상속)
  - Editor/: PuzzleEditorForm(기본 에디터), ModeOptionsEditor(종류별 설정 화면. 설정이 없는 종류는 CreateOptionsEditor가 null)
  - Imaging/: BlockImaging(양자화 ↔ Bitmap: Core.Imaging.BlockQuantizer 호출, 블럭 그림 그리기), ImageTools(자르기·고정 크기·썸네일, 맞춤 방식 ImageFit: 채우기·전체 보이기·늘이기), TileSimilarity(똑같아 보이는 타일)
- PuzzleBox.Windows (WinExe, puzzlebox.exe): 셸. 실행 폴더의 PuzzleBox.*.Gui.dll 에서 IPuzzleModule 자동 검색
  - 아이콘: app.ico(프로그램) · editor.ico(퍼즐 만들기 창들), exe에 리소스로 넣고 AppBranding.Icon/EditorIcon. 창 제목 "이름 - PuzzleBox v버전" (AppBranding.Apply)
  - 도움말 › PuzzleBox 정보 (AboutForm): 버전 · 빌드 날짜(csproj AssemblyMetadata BuildDate) · 게임 설명
  - exe 옆 puzzles\ (만든 퍼즐 .pzbx), saves\ (진행 .pzsave, 30초·비활성화·종료 때 자동 저장)
  - 퍼즐 파일 하나를 모든 종류로 플레이: 파일을 열면 지금 화면의 종류로, 탐색 막대에서 종류를 바꾸면 같은 퍼즐이 그 종류로 열림
  - 퍼즐 시작 두 가지: 퍼즐 파일 열기(Ctrl+O) / 이미지로 플레이(Ctrl+I, Gui/Editor/QuickPlayForm: 자르기 · 크기 · 맞춤 · 종류 · 종류별 설정 · 답안(선택) → 바로 플레이, '퍼즐 파일로도 저장' 선택). 끌어 놓기도 둘 다. 저장 안 한 퍼즐(MainForm._unsaved)은 진행 파일을 남기지 않고, 설정 저장 요청 때 파일로 저장할지 물음
- 퍼즐 종류별 한 쌍: PuzzleBox.<종류>.Core (규칙·생성·판정) + PuzzleBox.<종류>.Gui (화면)
  - Rotation, Sliding, Jigsaw, Nonogram, LinkPix, HiddenObject, SpotDiff, Minesweeper, Territory, Maze, Coloring
  - Coloring(컬러링): 도안(이미지 · zip 도안집 · 퍼즐 파일)을 채우기(LineArt: 선으로 막힌 영역) · 브러시(MyNote 브러시를 System.Drawing으로: Brushes/BrushCatalog · StrokeSampler는 Core, BrushPainter · BrushTexture는 Gui)로 칠함. 진행 파일엔 칠한 기록만 (열 때 다시 그림). 화면이 직접 연 도안은 IPuzzlePage.PlayRequested로 셸에 넘김 (Id: 파일 경로 · zip 항목으로 고정)
    - 팔레트: 그림마다의 색은 진행 파일에, 팔레트 목록(PaletteLibrary: 기본 제공 9개 + 사용자 팔레트 추가 · 삭제)은 exe 옆 setting\coloring\palettes.json (PaletteStore). 사용자 팔레트를 골라 쓰는 중이면 색을 고칠 때 그 팔레트에도 저장
- tests/PuzzleBox.Core.Tests: xUnit

## 규칙

- *.Core 는 net8.0 (Windows 전용 API·System.Drawing 금지) → 안드로이드에서 그대로 재사용
- *.Gui 는 net8.0-windows. UI 프레임워크가 바뀌어도 Gui 층만 교체
- 종류끼리 서로 참조 금지. 여러 종류가 쓰는 기능만 PuzzleBox.Core / PuzzleBox.Gui 에 추가
- 모드 Id(IPuzzleMode.Id)는 파일에 저장되므로 함부로 바꾸지 않음. 바꿀 때는 Core/Modes/ModeIds.Renamed에 예전 Id → 새 Id를 넣고 Format을 올림 (예: picross → nonogram, 형식 3). 파일 구조가 바뀌면 Format 버전을 올리고 변환
- 퍼즐 파일은 종류에 묶이지 않음: 이미지(원본·답안)가 기본, 종류별 설정은 PuzzleDocument.Modes[모드 Id] (형식 2. 형식 1의 ModeData는 불러올 때 변환)
  - 화면은 Options(puzzle)로 자기 설정만 읽고, 없으면 기본값으로 플레이 (필요한 데이터는 플레이할 때 생성). 정말 못 하면 Unplayable에서 이유를 돌려줌
  - 퍼즐 파일에는 이미지와 설정값만: 이미지·설정·시드로 만들 수 있는 데이터(픽셀 칸, 경로, 모양 마스크, 다른 곳 영역, 적·장애물 배치 …)는 저장하지 않고 플레이할 때 StartNew/Restore에서 Settings · Seed로 생성 (숨은그림 아이템 이미지·배치는 예외: 직접 만든 내용)
  - 설정은 에디터(ModeOptionsEditor)와 플레이 화면 맨 위 설정 줄(PlaySettingsBar) 둘 다에서 바꿈. 화면 훅: NormalizeSettings · ShowSettings · ReadSettings. '새 퍼즐'(새로 섞기)에서 파일 설정과 다르면 파일에도 저장할지 물음 → 셸이 연 파일에 저장 (IPuzzlePage.SaveRequested)
  - 진행 파일에 그 판의 Settings · Seed도 저장 (이어 하기 때 같은 판을 다시 생성)
  - 진행 파일은 퍼즐 Id + 모드 Id마다 하나 (saves\{퍼즐 Id}.{모드 Id}.pzsave)
  - 종류별 자산 이름은 "모드Id/…" (에디터가 종류별로 모아 저장)
- 시드 기반 생성은 SeededRandom 사용 (System.Random 금지: 플랫폼 간 결과가 같아야 함)
- 패키지 버전은 Directory.Build.props 한 곳에서 관리
- 파일당 300줄 이하, UI와 로직 분리

## 진행 상황 (기획서 8.1)

- 1단계 완료: 공통 뼈대, 기본 에디터, 회전, 슬라이딩
- 2단계 완료: 실루엣/답안, 숨은그림, 틀린그림, 미로찾기
- 3단계 완료: 지뢰찾기, 직소
- 4단계 완료: 노노그램, Link-a-Pix, 땅따먹기
- 5단계: 컬러링 (채우기 · 팔레트 고르기/사용자 팔레트 · 색 추가/삭제/교체 · 브러시 11종 · zip 도안집)
- 공용 플레이: Play/PlayPageBase(시간·감점·완성·진행 저장), Play/ZoomPanView(확대·이동·그리기 끌기), Core/Play/FindProgress(찾기 퍼즐 진행), Imaging/ScaledImageCache(화면 크기 그림 캐시)
- 이미지 고정 크기: ImagePreset (정사각형 2520×2520 · 가로 2520×1440 · 세로 1440×2520)

## 새 퍼즐 종류 추가

1. src/PuzzleBox.<종류>.Core: <종류>Mode (IPuzzleMode), <종류>Options
2. src/PuzzleBox.<종류>.Gui: <종류>Module (IPuzzleModule, 에디터용 CreateOptionsEditor), <종류>Page (격자 퍼즐은 BoardPageBase 상속)
3. PuzzleBox.Windows.csproj 에 .Gui 참조 한 줄 + 솔루션에 추가 (Modes/<종류> 폴더)

## 빌드/검증

- dotnet build PuzzleBox.sln (구성: Debug · Release · Build, 예: dotnet build -c Build → bin\Build\)
- dotnet test tests/PuzzleBox.Core.Tests

## 주의

- 사용자 대화는 한국어
