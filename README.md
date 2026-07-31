# Overlaid

Overlaid는 사용자가 지정한 게임 화면의 작은 영역만 OCR로 읽어 보스 체력이나
레이드 시간이 설정한 기준에 도달하면 클릭을 가로채지 않는 PIP 알림을 띄우는
Windows 프로그램입니다.

게임 프로세스의 메모리·패킷·파일을 읽지 않고 입력도 자동화하지 않습니다.
판단에 사용하는 데이터는 Windows가 화면에 출력한 픽셀과 사용자 설정뿐입니다.

> 현재 상태: `0.1.0` 범용 MVP입니다. 핵심 자동 테스트와 Windows x64 교차
> 빌드는 통과했지만, 실제 Windows·대상 게임·안티치트·8시간 장시간 검증은
> 아직 진행 전입니다.

## 문서 안내

- [개발 인수인계서](docs/HANDOFF.md): 현재 상태, 검증 범위, 미완료 작업,
  후속 에이전트용 시작 프롬프트
- [아키텍처](docs/ARCHITECTURE.md): 화면 캡처부터 알림까지의 처리 흐름과
  자원 관리 설계
- [Windows 검증 체크리스트](docs/WINDOWS_TEST_CHECKLIST.md): 실기기,
  다중 모니터, OCR, 8시간 soak test 항목
- [서드파티 고지](THIRD-PARTY-NOTICES.md): OCR·그래픽 라이브러리 라이선스
- [저장소 작업 규칙](AGENTS.md): 후속 에이전트가 지켜야 할 제품 경계와 검증 규칙

## 주요 기능

- 마우스로 보스 체력·레이드 시간 OCR 영역 지정
- `%`, 일반 숫자, `MM:SS`, `HH:MM:SS`, `현재값/최대값` 인식
- 임계값 이하/이상, crossing, 연속 확인, 허용 오차, 반복 및 cooldown 규칙
- 게임 조작을 방해하지 않는 최상단 클릭 통과 알림
- 프로필별 OCR 영역·기믹 규칙 저장
- DXGI Desktop Duplication 우선 사용 및 GDI 자동 대체
- 선택 영역만 GPU에서 복사하고 화면이 같으면 OCR을 건너뛰는 저자원 처리
- 저장 스크린샷으로 OCR 설정을 시험하는 replay 모드

## 실행 환경

- Windows 10 2004(빌드 19041) 이상, 64비트
- DirectX 11 지원 그래픽 환경
- [Microsoft Visual C++ 2015–2022 재배포 가능 패키지(x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)

.NET 런타임은 게시 파일에 포함되므로 별도로 설치하지 않아도 됩니다.
macOS와 32비트 Windows에서는 실행되지 않습니다.

## 설치와 실행

1. 포터블 ZIP의 압축을 한 폴더에 풉니다.
2. `Overlaid.exe`와 `tessdata` 폴더가 같은 위치에 있는지 확인합니다.
3. Visual C++ x64 재배포 패키지를 설치합니다.
4. `Overlaid.exe`를 실행합니다.

`tessdata/eng.traineddata`를 이동하거나 삭제하면 OCR 엔진을 시작할 수 없습니다.
현재 배포 파일은 코드 서명 전이므로 Windows SmartScreen 경고가 표시될 수
있습니다.

## 처음 설정하기

1. 게임을 창 모드 또는 테두리 없는 창 모드로 실행합니다.
2. `OCR 영역` 탭에서 `보스 체력`을 선택하고 `화면에서 선택`을 누릅니다.
3. 화면에 표시된 숫자만 최대한 작고 정확하게 드래그합니다. 아이콘과 게이지,
   움직이는 배경은 가능한 한 제외합니다.
4. `선택 영역 OCR 한 번 테스트`로 OCR 원문, 변환값, 신뢰도를 확인합니다.
5. 시간도 같은 방식으로 설정합니다. 시간 규칙의 임계값은 초 단위이므로
   5분은 `300`입니다.
6. `기믹 규칙` 탭에서 기준 영역, 판정 방향, 임계값, 연속 확인 횟수,
   알림 문구를 설정합니다.
7. `모니터링` 탭에서 `알림 테스트`로 PIP 위치를 확인합니다.
8. `모니터링 시작`을 누릅니다.

OCR 영역은 한 모니터 안에 있어야 합니다. 실수로 전체 화면을 선택해 자원을
많이 사용하는 것을 막기 위해 가로 1600px, 세로 500px, 총 300,000픽셀
이하로 제한합니다.

## OCR 보정 순서

OCR이 불안정하면 아래 순서로 조정하는 것이 좋습니다.

1. 숫자 바깥 영역을 줄여 OCR 사각형을 더 작게 선택
2. `이미지 확대 배율`을 3에서 4로 변경
3. 밝은 글자가 어두운 배경에 있다면 `흑백 반전` 전환
4. `이진화 방식`을 `Otsu`, `Fixed`, `None` 순으로 비교
5. 올바른 값까지 제외된다면 최소 신뢰도를 조금 낮춤
6. 순간 오인식이 알림으로 이어지면 연속 확인 횟수를 2~3으로 올림
7. 물리적으로 불가능한 값 변화가 있다면 초당 최대 변화량 설정

현재 UI에서는 `FixedThreshold`의 숫자와 전처리 border를 직접 편집하지
못합니다. 필요하면 설정 JSON으로 변경할 수 있지만, 우선은 `Otsu`와 영역
크기 조정을 권장합니다.

## 값 형식

- `Percent`: `87.5%`는 `87.5`, `250/500`은 `50`으로 변환합니다.
- `Number`: 화면의 일반 숫자를 그대로 사용합니다.
- `Duration`: `12:34` 또는 `01:23:45`를 초로 변환합니다.

OCR은 숫자 UI에서 자주 혼동되는 `O/o`를 `0`, `I/l/|`를 `1`로
정규화합니다. 영역에서 숫자가 아닌 글자는 최대한 제외해야 합니다.

## 기믹 규칙

- `AtOrBelow`: 값이 임계값 이하일 때 판정합니다. 감소하는 체력과 남은 시간에
  적합합니다.
- `AtOrAbove`: 값이 임계값 이상일 때 판정합니다. 증가하는 전투 경과 시간에
  적합합니다.
- `허용 오차`: 임계값 주변의 작은 OCR 흔들림을 허용합니다.
- `연속 확인 횟수`: 조건이 여러 관측에서 이어져야 알림을 발생시킵니다.
- `임계값을 실제로 통과한 경우에만 알림`: 시작 시 이미 조건 안쪽이면 울리지
  않고 반대편 값이 먼저 관측된 뒤 진입할 때 알립니다.
- `반복 알림`: 조건에서 벗어난 뒤 다시 진입했고 cooldown도 지났을 때 다시
  알립니다. 꺼두면 한 모니터링 세션에 한 번만 알립니다.

기본 저자원 모드는 영역별 최대 5회/초로 제한합니다. 체력은 200~500ms,
시간은 500~1000ms 주기로 시작하는 것을 권장합니다.

## 설정과 로그

- 설정: `%LOCALAPPDATA%\Overlaid\settings.json`
- 오류 로그: `%LOCALAPPDATA%\Overlaid\logs\crash-날짜.log`

설정 파일이 손상되면 기존 파일을 `settings.json.invalid-날짜`로 보존하고
기본 설정으로 시작합니다. 현재 설정 schema는 버전 1이며 별도의 migration
기능은 아직 없습니다.

## 스크린샷 replay 모드

OCR 영역만 잘라낸 PNG/BMP/JPEG 파일을 이름순으로 폴더에 넣고 Windows에서
다음처럼 실행합니다.

```powershell
.\Overlaid.exe --replay-directory C:\OverlaidSamples\BossHealth
```

한 OCR 영역만 활성화해 보정하는 것이 가장 예측 가능합니다. 이미지가 선택
영역과 같은 크기면 잘린 ROI로 처리하고, 그 외에는 전체 이미지에서 저장된
좌표로 잘라냅니다.

## 작동 방식과 자원 관리

```text
지정 화면 영역
  → DXGI ROI 복사
  → 회색조·확대·이진화
  → 화면 변경 fingerprint 확인
  → 변경된 경우에만 Tesseract OCR
  → 값 범위·신뢰도·변화량 검사
  → 연속 확인·임계값 규칙
  → 클릭 통과 PIP
```

- 전체 화면이 아니라 선택 영역 크기의 CPU 버퍼만 만듭니다.
- 같은 그래픽 어댑터의 모니터는 D3D11 device/context를 공유합니다.
- 선택 영역 staging texture를 재사용합니다.
- 화면이 같으면 OCR 결과를 cache하되 연속 확인 관측은 계속 진행합니다.
- 모니터링 worker는 하나이며 프레임 작업을 누적하지 않습니다.
- PIP 대기열은 최대 8개입니다.
- DXGI가 실패하거나 회전된 모니터에서는 GDI 호환 모드로 전환합니다.

상세 내용은 [아키텍처 문서](docs/ARCHITECTURE.md)에 있습니다.

## 개발 환경

필수 도구:

- .NET 10 SDK
- Windows 실행 검증용 Windows 10/11 x64
- 설치 파일 생성 시 Inno Setup 6

패키지 복원:

```bash
dotnet restore Overlaid.slnx --disable-build-servers
```

핵심 테스트:

```bash
dotnet run --project tests/Overlaid.Core.Tests/Overlaid.Core.Tests.csproj \
  --configuration Release --no-restore --disable-build-servers \
  -p:UseSharedCompilation=false
```

전체 Release 빌드:

```bash
dotnet build Overlaid.slnx --configuration Release --no-restore \
  --disable-build-servers -p:UseSharedCompilation=false -m:1
```

macOS에서도 Windows WPF 프로젝트를 교차 컴파일할 수 있지만 EXE 실행과
Windows API 검증은 할 수 없습니다. 이 저장소 환경에서는 병렬 solution
build가 멈춘 적이 있어 `-m:1`을 사용합니다.

Windows 포터블 게시:

```powershell
.\scripts\publish-win-x64.ps1
```

스크립트는 restore, 핵심 테스트, self-contained single-file publish를
순서대로 실행하고 `artifacts\publish\win-x64`에 결과를 만듭니다.

설치 프로그램 생성:

```text
Inno Setup 6에서 installer\Overlaid.iss 컴파일
```

Inno Setup 스크립트는 준비되어 있지만 실제 Windows installer 컴파일은 아직
검증하지 않았습니다.

## 프로젝트 구조

```text
src/Overlaid.Core
  Windows 비종속 모델, OCR 문자열 파서, 값 필터, 기믹 규칙

src/Overlaid.App
  WPF UI, 영역 선택, DXGI/GDI 캡처, 이미지 전처리, Tesseract, PIP

tests/Overlaid.Core.Tests
  외부 테스트 프레임워크가 없는 콘솔 회귀 테스트

docs
  아키텍처, 상세 인수인계, Windows 실기기 체크리스트
```

후속 개발자는 [AGENTS.md](AGENTS.md)와 [개발 인수인계서](docs/HANDOFF.md)를
먼저 읽어야 합니다.

## 현재 검증 결과

- Release solution build: 경고 0개, 오류 0개
- Core 자동 테스트: 10/10 통과
- Windows x64 self-contained single-file publish 성공
- 포터블 ZIP 무결성 검사 통과

아직 검증하지 않은 범위:

- 실제 Windows에서 EXE 시작과 Tesseract 네이티브 로드
- 대상 게임의 UI 폰트별 OCR 정확도
- 다중 모니터, 혼합 DPI, HDR, 독점 전체 화면
- 실제 안티치트 환경
- 5~8시간 CPU/GPU/RAM/handle 측정
- 설치 파일과 코드 서명

자세한 우선순위와 알려진 제한은
[개발 인수인계서](docs/HANDOFF.md#11-아직-남은-문제와-우선순위)에 있습니다.

## 대상 게임 보정에 필요한 자료

게임별 정확도 작업을 시작하려면 다음 자료가 필요합니다.

- 게임 이름과 창/전체 화면 모드
- 해상도, Windows DPI, 게임 UI 배율
- 보스 체력의 대표값과 자릿수 전환 화면
- 레이드 시간의 대표값과 자릿수 전환 화면
- 밝고 어두운 전투 배경, 화면 효과가 포함된 실패 사례
- 실제 기믹 임계값과 원하는 알림 문구

가능하면 원본 전체 화면과 정확히 잘라낸 OCR 영역을 함께 준비하고 채팅,
닉네임 등 개인정보는 제거해 주세요.

## 게임 약관과 사용상 주의

이 프로그램의 구현 범위는 화면 캡처, OCR, 사용자 알림뿐입니다. 자동 입력,
매크로, 프로세스 주입, 메모리 읽기, 패킷 분석, 게임 파일 변조 기능은
포함하지 않습니다.

다만 허용 여부는 게임과 운영사 정책에 따라 다르며 화면 기반 오버레이도
금지하는 게임이 있을 수 있습니다. 사용 전 대상 게임의 최신 운영정책과
고객센터 안내를 확인해야 합니다. 이 문서는 특정 게임에서의 사용 허가를
보장하지 않습니다.
