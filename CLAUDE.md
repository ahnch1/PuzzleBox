# PuzzleBox

이미지로 만드는 퍼즐 게임 모음. C#, .NET 8. 기획: doc/퍼즐게임_기획서.md

## 구조

- PuzzleBox.Core (net8.0): 공용 엔진, UI 무관. IPuzzleMode, 퍼즐/진행 모델, 격자, SeededRandom, 암호화 저장(.pzbx), 진행 파일(.pzsave)
- PuzzleBox.Gui (net8.0-windows, WinForms): 공용 화면 계약(IPuzzleModule, IPuzzlePage), 테마, 공용 부품
- PuzzleBox.Windows (WinExe, puzzlebox.exe): 셸. 실행 폴더의 PuzzleBox.*.Gui.dll 에서 IPuzzleModule 자동 검색
- 퍼즐 종류별 한 쌍: PuzzleBox.<종류>.Core (규칙·생성·판정) + PuzzleBox.<종류>.Gui (화면)
  - Rotation, Sliding, Jigsaw, Picross, LinkPix, HiddenObject, SpotDiff, Minesweeper, Territory, Maze
- tests/PuzzleBox.Core.Tests: xUnit

## 규칙

- *.Core 는 net8.0 (Windows 전용 API·System.Drawing 금지) → 안드로이드에서 그대로 재사용
- *.Gui 는 net8.0-windows. UI 프레임워크가 바뀌어도 Gui 층만 교체
- 종류끼리 서로 참조 금지. 여러 종류가 쓰는 기능만 PuzzleBox.Core / PuzzleBox.Gui 에 추가
- 모드 Id(IPuzzleMode.Id)는 파일에 저장되므로 바꾸지 않음. 파일 구조가 바뀌면 Format 버전을 올리고 변환
- 시드 기반 생성은 SeededRandom 사용 (System.Random 금지: 플랫폼 간 결과가 같아야 함)
- 패키지 버전은 Directory.Build.props 한 곳에서 관리
- 파일당 300줄 이하, UI와 로직 분리

## 새 퍼즐 종류 추가

1. src/PuzzleBox.<종류>.Core: <종류>Mode (IPuzzleMode), <종류>Options
2. src/PuzzleBox.<종류>.Gui: <종류>Module (IPuzzleModule), <종류>Page (IPuzzlePage)
3. PuzzleBox.Windows.csproj 에 .Gui 참조 한 줄 + 솔루션에 추가 (Modes/<종류> 폴더)

## 빌드/검증

- dotnet build PuzzleBox.sln (구성: Debug · Release · Build, 예: dotnet build -c Build → bin\Build\)
- dotnet test tests/PuzzleBox.Core.Tests

## 주의

- 사용자 대화는 한국어
