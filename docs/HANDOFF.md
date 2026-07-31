# Overlaid 개발 인수인계서

- 작성 기준일: 2026-07-31
- 현재 버전: 0.1.0
- 상태: 범용 MVP 구현 및 Windows x64 교차 빌드 완료, Windows 실기기 검증 전

## 1. 가장 먼저 알아야 할 내용

Overlaid는 게임 화면의 사용자가 지정한 작은 영역을 OCR로 읽고 보스 체력이나
레이드 시간이 임계값을 통과하면 PIP 알림을 띄우는 Windows 프로그램이다.

이 프로젝트의 핵심 요구사항은 단순한 구현 취향이 아니라 제품 경계다.

- 화면에 보이는 픽셀만 사용한다.
- 게임 메모리, 패킷, 내부 API, 로그 파일을 읽지 않는다.
- 프로세스 주입, 후킹, 키보드·마우스 자동 입력을 하지 않는다.
- 전체 화면이 아니라 사용자가 지정한 OCR 영역만 처리한다.
- 5시간 이상 실행을 전제로 CPU, GPU, 메모리, 핸들 누적을 억제한다.

성능 개선이나 OCR 정확도 향상을 이유로 이 경계를 넘어서는 기능을 추가하면
안 된다. 화면 OCR 오버레이도 게임별로 금지될 수 있으므로 약관 허용 여부를
코드만 보고 보장해서도 안 된다.

## 2. 현재 저장소 상태

인수인계서 작성 시점의 상태는 다음과 같다.

- 브랜치: `main`
- 원격 저장소: `https://github.com/wjy308/overlaid-exe.git`
- 기준선: 이 문서와 0.1.0 MVP 전체를 포함한 최초 커밋
- 소스 파일: `main`에서 추적
- 로컬 포터블 결과물: `Overlaid-0.1.0-win-x64-portable.zip`
- 포터블 ZIP은 `.gitignore` 대상이며 Git clone으로 전달되지 않음

후속 작업자는 먼저 아래 명령으로 실제 상태를 다시 확인해야 한다.

```bash
git status --short
git log --oneline -5
git remote -v
```

사용자 승인 없이 기존 파일을 삭제하거나 `git reset --hard`,
`git checkout --` 같은 명령으로 초기화하지 않는다. 추가 commit이나 push도
요청 범위와 현재 변경을 확인한 뒤 수행한다.

## 3. 구현 완료 범위

### 사용자 기능

- 레이드 프로필 추가·삭제·선택
- 보스 체력 및 레이드 시간 OCR 영역 추가·삭제
- 전체 가상 데스크톱 위에서 마우스로 물리 픽셀 영역 선택
- `%`, 일반 숫자, `MM:SS`, `HH:MM:SS`, `현재값/최대값` 파싱
- 이미지 확대, Otsu/고정값/무이진화, 흑백 반전 전처리
- 영역별 OCR 주기, 값 범위, 최소 신뢰도, 최대 변화량 설정
- 임계값 이하/이상, 허용 오차, 연속 확인, crossing, cooldown, 반복 규칙
- 클릭 통과·비활성·최상단 PIP 알림
- 오버레이 위치와 표시 시간 설정
- 설정 JSON 자동 저장 및 손상 파일 백업
- OCR 영역 한 번 테스트
- PIP 알림 테스트
- PNG/BMP/JPEG 스크린샷 replay 모드

### 저자원 처리

- DXGI Desktop Duplication 우선 사용
- DXGI 실패 시 GDI `BitBlt`로 자동 대체
- GPU에서 선택 영역 크기만 staging texture로 복사
- 같은 그래픽 어댑터의 출력들이 D3D11 device/context를 공유
- 영역 크기별 staging texture 재사용
- 단일 background worker에서 영역별 다음 실행 시각 관리
- 저자원 모드 최소 간격 200ms, 일반 모드 최소 100ms
- 전처리 결과 fingerprint가 같으면 Tesseract 호출 생략
- 동일 화면에서는 캐시된 OCR 결과의 관측 시각만 갱신해 연속 확인은 유지
- 오버레이 알림 대기열 최대 8개
- OCR 영역 최대 크기 제한

`CaptureLimits`의 현재 상한은 가로 1600px, 세로 500px,
총 300,000픽셀이다. 전체 화면 오선택으로 큰 버퍼와 OCR 작업이 생기는 것을
막기 위한 값이다.

### 오류 방어

- OCR 문자를 `0123456789%:./`로 제한
- 숫자 UI에서 흔한 `O/o → 0`, `I/l/| → 1` 혼동 정규화
- 최소/최대값과 OCR 신뢰도 검사
- 직전 승인값 대비 초당 최대 변화량 검사
- 규칙별 기본 연속 확인 2회
- 동일 오류 UI 로그를 최대 10초에 한 번만 보고
- Tesseract 네이티브 초기화 실패 시 VC++ 런타임 안내
- 앱 UI 스레드 예외를 `%LOCALAPPDATA%\Overlaid\logs`에 기록

## 4. 검증 완료 범위

작성 시점에 다음 검증을 통과했다.

- .NET 10 Release solution build: 경고 0개, 오류 0개
- `Overlaid.Core.Tests`: 10/10 통과
- `win-x64` self-contained single-file publish 성공
- 결과 EXE가 `PE32+ GUI x86-64` 형식임을 확인
- 포터블 ZIP 압축 무결성 검사 통과

자동 테스트 항목:

1. 퍼센트 파싱
2. 현재값/최대값 퍼센트 파싱
3. 타이머 파싱
4. OCR 혼동 문자 정규화
5. 임계값 crossing 및 연속 확인
6. 일회성 규칙
7. 반복 규칙과 cooldown
8. 비정상 값 필터링
9. 설정 JSON 왕복
10. 프로필 검증

검증하지 못한 항목:

- Windows에서 실제 EXE 실행
- 실제 게임 위 영역 선택과 DXGI 캡처
- Tesseract 네이티브 DLL 로드
- 혼합 DPI 다중 모니터 좌표
- HDR 및 독점 전체 화면
- 오버레이 click-through와 캡처 제외 동작
- 대상 게임 안티치트 호환성
- 실제 게임 폰트 OCR 정확도
- 5~8시간 CPU/GPU/RAM/handle soak test
- Inno Setup 설치 프로그램 컴파일
- `publish-win-x64.ps1` 자체를 Windows PowerShell에서 실행
  (동일한 `dotnet` test/build/publish 명령은 개별 검증)

macOS 교차 빌드는 컴파일 검증일 뿐 위 Windows 런타임 검증을 대신하지 않는다.

## 5. 기술 스택과 의존성

- C# / .NET 10
- WPF, `net10.0-windows10.0.19041.0`
- x64 only
- Vortice.Direct3D11 3.8.3
- Vortice.DXGI 3.8.3
- TesseractOCR 5.5.2
- `tessdata_fast` English `eng.traineddata`
- Inno Setup 6용 `.iss` 스크립트
- GitHub Actions `windows-latest`

패키지 버전은 `Directory.Packages.props`에서 중앙 관리한다. Tesseract 네이티브
DLL은 Visual Studio 2022로 빌드되어 Microsoft Visual C++ 2015–2022 x64
재배포 가능 패키지가 필요하다.

## 6. 디렉터리와 책임

```text
.
├── AGENTS.md                         후속 에이전트 작업 규칙
├── README.md                         사용자·개발자 시작 문서
├── Directory.Build.props             공통 컴파일/분석 설정
├── Directory.Packages.props          NuGet 버전
├── Overlaid.slnx                     solution
├── docs/
│   ├── ARCHITECTURE.md               설계와 자원 제어
│   ├── HANDOFF.md                    이 문서
│   └── WINDOWS_TEST_CHECKLIST.md     실기기 검증표
├── installer/Overlaid.iss            Inno Setup 정의
├── scripts/publish-win-x64.ps1       테스트 후 Windows 게시
├── src/
│   ├── Overlaid.Core/                순수 모델·파서·필터·규칙
│   └── Overlaid.App/                 WPF·캡처·OCR·모니터링
└── tests/Overlaid.Core.Tests/        의존성 없는 콘솔 회귀 테스트
```

핵심 파일별 책임:

- `Capture/DesktopDuplicationCaptureSource.cs`: DXGI 출력 열거, ROI GPU 복사
- `Capture/GdiRegionCaptureSource.cs`: 호환 캡처
- `Capture/HybridCaptureSource.cs`: DXGI에서 GDI로 대체
- `Capture/ReplayCaptureSource.cs`: 저장 이미지 재생
- `Ocr/ImagePreprocessor.cs`: BGRA→grayscale, 이진화, BMP, fingerprint
- `Ocr/TesseractOcrEngine.cs`: 숫자 전용 Tesseract adapter
- `Monitoring/MonitoringCoordinator.cs`: 영역 스케줄링과 전체 pipeline
- `Services/OcrTextParser.cs`: OCR 문자열을 의미 있는 값으로 변환
- `Services/ReadingGuard.cs`: 신뢰도·범위·변화량 필터
- `Services/MechanicEngine.cs`: 규칙별 상태와 알림 판정
- `Views/MainWindow.*`: 설정 UI와 lifecycle
- `Views/OverlayWindow.*`: PIP 대기열과 click-through
- `Views/RegionSelectionWindow.*`: 물리 픽셀 영역 선택

## 7. 런타임 흐름

### 앱 시작

1. `MainWindow`가 `AppSettingsStore`에서 JSON을 읽는다.
2. 설정이 없으면 `DefaultSettingsFactory`가 기본 프로필을 만든다.
3. 설정이 손상되면 원본을 `.invalid-날짜`로 복사하고 기본값을 사용한다.
4. 오버레이 창 객체를 만들지만 알림 전까지 표시하지 않는다.

### 모니터링 시작

1. UI binding 값을 설정 객체에 반영하고 저장한다.
2. `ProfileValidator`로 영역과 규칙을 검사한다.
3. `HybridCaptureSource`와 `TesseractOcrEngine`을 만든다.
4. `MonitoringCoordinator`가 단일 worker를 시작한다.
5. 활성 영역별 interval에 맞춰 `ProcessRegion`을 호출한다.

### 한 영역 처리

1. DXGI 또는 GDI로 ROI를 BGRA 버퍼에 담는다.
2. 확대·회색조·이진화·반전을 적용해 8-bit BMP를 만든다.
3. fingerprint가 이전과 같으면 이전 OCR 문자열과 신뢰도를 재사용한다.
4. 달라졌으면 Tesseract를 한 번 호출하고 결과를 cache한다.
5. 문자열을 `decimal` 값으로 변환한다. Duration의 내부 단위는 초다.
6. `ReadingGuard`가 이상값을 버린다.
7. `MechanicEngine`이 활성 규칙을 평가한다.
8. alert가 발생하면 UI dispatcher를 통해 PIP queue에 넣는다.

## 8. 설정 모델

설정 경로:

```text
%LOCALAPPDATA%\Overlaid\settings.json
```

현재 `SchemaVersion`은 1이다. 별도의 마이그레이션 계층은 아직 없다.

주요 값:

- `AppSettings`: 활성 프로필, 오버레이 위치·시간, 저자원 모드
- `RaidProfile`: OCR 영역 목록과 기믹 규칙 목록
- `CaptureRegion`: 물리 좌표, 형식, 주기, 필터, 전처리
- `MechanicRule`: 방향, 임계값, 오차, 확인 횟수, crossing, 반복, cooldown

`Duration`은 파싱 후 초 단위 `decimal`로 저장·판정한다. `Percent`의
`현재/최대` 형식은 0~100 백분율로 변환한다.

모델 필드를 추가하거나 enum 값을 바꿀 때는 다음을 확인한다.

1. 이전 JSON을 역직렬화할 수 있는가?
2. 기본값은 안전한가?
3. `SchemaVersion` 증가와 명시적 마이그레이션이 필요한가?
4. UI binding과 `ProfileValidator`가 새 필드를 다루는가?
5. JSON 왕복 테스트가 있는가?

## 9. 빌드와 테스트

### 필수 도구

- .NET 10 SDK
- 패키지 복원을 위한 NuGet 네트워크
- 앱 실행과 실기기 테스트에는 Windows x64
- 설치 파일 생성에는 Inno Setup 6

### 최초 복원

```bash
dotnet restore Overlaid.slnx --disable-build-servers
```

### 핵심 테스트

```bash
dotnet run --project tests/Overlaid.Core.Tests/Overlaid.Core.Tests.csproj \
  --configuration Release --no-restore --disable-build-servers \
  -p:UseSharedCompilation=false
```

테스트 프로젝트는 xUnit/NUnit 패키지 대신 `Program.cs`의 작은 자체 runner를
사용한다. 새 테스트는 상단 테스트 배열에 이름과 delegate를 추가하고 아래에
검증 함수를 작성한다.

### 전체 빌드

```bash
dotnet build Overlaid.slnx --configuration Release --no-restore \
  --disable-build-servers -p:UseSharedCompilation=false -m:1
```

이 macOS 환경에서는 병렬 solution build가 멈춘 적이 있어 `-m:1`이
필요했다. WPF 프로젝트는 macOS에서 교차 컴파일되지만 실행되지는 않는다.

### Windows 게시

권장:

```powershell
.\scripts\publish-win-x64.ps1
```

수동:

```powershell
dotnet publish src\Overlaid.App\Overlaid.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  --no-restore `
  --disable-build-servers `
  -p:UseSharedCompilation=false `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:PublishReadyToRun=false `
  -p:EnableCompressionInSingleFile=true `
  -m:1 `
  --output artifacts\publish\win-x64
```

`PublishReadyToRun=false`와 single-file 압축은 시작 시 한 번의 압축 해제 비용을
받는 대신 배포 파일을 줄인다. 장시간 레이드에서는 시작 시간보다 지속 자원
사용이 중요하다는 판단으로 선택했다.

게시 폴더에는 최소한 다음 파일이 있어야 한다.

```text
Overlaid.exe
README.md
THIRD-PARTY-NOTICES.md
tessdata/eng.traineddata
```

`tessdata`를 EXE와 분리하면 OCR이 시작되지 않는다.

## 10. Replay 모드

Windows에서 게임 없이 저장 스크린샷으로 OCR을 재현할 수 있다.

```powershell
.\Overlaid.exe --replay-directory C:\OverlaidSamples\BossHealth
```

- 지원 형식: PNG, BMP, JPG, JPEG
- 파일명 기준 정렬 후 순환
- 이미지 크기가 ROI와 같으면 이미 잘린 이미지로 간주
- 그 외에는 전체 이미지에서 저장된 ROI 좌표로 crop
- 여러 활성 영역이 있으면 한 capture마다 이미지 index가 진행되므로 한 영역만
  활성화해 보정하는 것이 가장 예측 가능
- replay도 WPF 앱이므로 macOS에서 실행할 수 없음

후속 개발에서 headless OCR calibration tool을 Core 또는 별도 console
프로젝트로 분리하면 CI와 macOS에서도 이미지 회귀 테스트가 가능해진다.

## 11. 아직 남은 문제와 우선순위

### P0: 실제 Windows smoke test

가장 먼저 Windows 10/11 x64 장비에서 다음을 확인한다.

1. VC++ x64 runtime 설치 후 EXE 시작
2. 기본 설정 생성
3. 영역 선택 좌표
4. 한 번 OCR 테스트
5. DXGI 실제 캡처와 GDI fallback
6. 알림 topmost, click-through, no-activate
7. 모니터링 중지와 앱 종료 후 프로세스·핸들 정리

결과는 `WINDOWS_TEST_CHECKLIST.md`에 환경과 함께 기록한다.

### P0: 대상 게임 OCR 보정

사용자에게 다음 자료가 필요하다.

- 게임 이름과 실행 모드
- 해상도, Windows DPI, 게임 UI 배율
- 체력 100%, 중간값, 한 자릿수, 소수점 화면
- 시간의 시작·중간·자릿수 전환 화면
- 밝은/어두운 배경과 전투 효과가 있는 화면
- 실제 기믹 임계값 목록

원본 전체 화면과 잘린 ROI를 함께 보관하되 채팅과 개인정보는 제거한다.
처음에는 영역·scale·invert·threshold·confidence 조합으로 보정하고, 데이터가
충분할 때만 숫자 전용 ONNX 모델을 검토한다.

### P0: 장시간 자원 검증

실제 레이드 장면에서 최소 8시간 동안 다음을 측정한다.

- CPU 평균/최대
- GPU engine별 사용량
- working set/private bytes
- handle, GDI object, USER object
- 1시간·5시간·8시간 증가 추세
- Alt+Tab, 해상도 변경, 모니터 절전 뒤 복구

목표 수치는 하드웨어에 따라 달라지므로 같은 장면에서 앱 켜짐/꺼짐을 비교한다.

### P1: 진단 및 보정 UX

- 캡처 원본과 전처리 결과 preview
- 실제 capture interval, OCR 호출 횟수, skip 비율 표시
- OCR 처리 시간과 최근 오류 표시
- `FixedThreshold`와 `BorderPixels` UI 편집
- overlay drag positioning
- DXGI→GDI fallback 이유를 UI에 표시
- 프로필 이름 편집

### P1: 자동화된 통합 검증

- 가짜 capture source와 OCR engine을 주입한 `MonitoringCoordinator` 테스트
- 동일 fingerprint에서도 연속 확인이 진행되는 회귀 테스트
- replay 이미지 fixture 기반 전처리·OCR snapshot 테스트
- duration에서 잘못된 `MM:SS` component 처리 정책 확정
- 예상 밖 worker 예외가 발생했을 때 모니터링 UI 상태 복구

### P1: 배포

- Windows에서 `installer/Overlaid.iss` 컴파일 검증
- VC++ runtime prerequisite 검사 또는 bootstrapper
- 아이콘과 버전 리소스
- 코드 서명 인증서와 SmartScreen 배포 절차
- GitHub Actions의 첫 Windows CI 실행 확인과 Release artifact 게시

### P2: 향후 기능

- 게임 폰트 전용 소형 ONNX OCR
- 한국어/영어 UI 리소스 분리
- system tray와 자동 최소화
- 설정 export/import
- 프로필 템플릿
- OCR calibration용 headless CLI

## 12. 알려진 제한

- OCR 영역은 한 모니터 내부에 완전히 있어야 한다.
- 회전 디스플레이는 DXGI에서 제외하고 GDI로 대체한다.
- 혼합 DPI 영역 선택은 구현했지만 Windows 실기기 검증 전이다.
- 독점 전체 화면은 게임과 그래픽 드라이버에 따라 캡처·오버레이가 다를 수 있다.
- `WDA_EXCLUDEFROMCAPTURE` 호출 성공 여부를 현재 UI에서 확인하지 않는다.
- `HybridCaptureSource`가 런타임에 GDI로 바뀌어도 시작 직후 UI 문구가 즉시
  갱신되지 않을 수 있다.
- 범용 English Tesseract 모델이므로 특수 게임 폰트 정확도는 보장되지 않는다.
- 고정 이진화 임계값과 border는 모델에는 있으나 현재 UI에서 직접 편집하지 못한다.
- 설정 `SchemaVersion`은 있지만 migration 구현은 없다.
- 설치 파일과 코드 서명은 아직 없다.

## 13. 확장 방법

### 새 OCR 엔진

1. `IOcrEngine`을 구현한다.
2. 입력은 `PreprocessedImage`, 출력은 `OcrResult` 계약을 유지한다.
3. 네이티브/모델 자원의 명시적 `Dispose`를 구현한다.
4. `MainWindow.CreateOcrEngine` 선택 로직을 factory로 분리하는 것을 우선 검토한다.
5. 동일 replay dataset에서 정확도·처리시간·메모리를 Tesseract와 비교한다.
6. 모델 파일과 라이선스를 게시 결과 및 notices에 포함한다.

### 새 값 형식

1. `MetricFormat`에 값을 추가한다.
2. `OcrTextParser.TryParse` 분기를 구현한다.
3. 값의 내부 단위를 문서화한다.
4. 기본 min/max와 새 영역 생성 UI를 조정한다.
5. 성공·실패·혼동문자 테스트를 추가한다.

### 새 캡처 방식

게임 메모리나 내부 API를 사용하는 방식은 허용되지 않는다. 화면 픽셀 캡처
방식만 `IRegionCaptureSource` 뒤에 추가할 수 있다. 새 방식은 ROI 복사,
다중 모니터, DPI, dispose, access-lost 복구, 장시간 handle 누적을 검증한다.

## 14. 후속 작업 완료 기준

작업 종류와 관계없이 다음을 만족해야 인수인계 가능한 상태다.

- 제품 경계를 유지했다.
- 관련 Core 테스트를 추가했고 전체 테스트가 통과한다.
- Release build 경고 0개, 오류 0개다.
- Windows 전용 변경은 실제 Windows 검증 여부를 명확히 기록했다.
- 자원 관련 변경은 측정 전/후 또는 최소한 측정 계획을 남겼다.
- README, architecture, handoff, checklist 중 영향받는 문서를 갱신했다.
- 게시 폴더의 EXE와 `tessdata` 배치를 확인했다.
- 새 의존성 라이선스를 notices에 반영했다.

## 15. 다른 에이전트에게 전달할 시작 프롬프트

아래 내용을 그대로 새 에이전트에게 전달할 수 있다.

```text
Overlaid 저장소의 후속 개발을 맡아줘.
먼저 AGENTS.md, README.md, docs/HANDOFF.md,
docs/ARCHITECTURE.md, docs/WINDOWS_TEST_CHECKLIST.md를 모두 읽고
git status와 git log를 확인해.

이 앱의 절대 경계는 게임 메모리·패킷·내부 API·입력 자동화를 사용하지 않고,
사용자가 선택한 Windows 화면 픽셀만 OCR로 읽는 것이다.

현재는 .NET 10 WPF 범용 MVP이며 macOS 교차 빌드와 Core 테스트 10/10은
통과했지만 Windows 실기기와 대상 게임 검증은 아직이다.

이번 작업 목표: <여기에 구체적인 작업을 적기>

기존 사용자 변경을 보존하고, 구현 후 관련 테스트·Release build·문서를
갱신해. Windows에서 직접 검증하지 못한 항목은 완료했다고 표현하지 마.
```

## 16. 다음 담당자가 가장 먼저 할 일

Windows 장비를 사용할 수 있다면 P0 smoke test가 최우선이다. Windows 장비가
없다면 `MonitoringCoordinator`를 Core 친화적으로 분리해 mock capture/OCR로
fingerprint cache와 연속 확인 pipeline을 자동 테스트하는 작업이 가장 가치가
높다. 대상 게임 스크린샷을 받았다면 다른 기능보다 OCR calibration dataset과
재현 가능한 실패 샘플을 먼저 만든다.
