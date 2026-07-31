# Overlaid repository instructions

이 파일은 저장소 전체에 적용된다. 작업을 시작하기 전에 `README.md`와
`docs/HANDOFF.md`를 먼저 읽는다.

## Product contract

Overlaid는 사용자가 지정한 Windows 화면 사각형만 캡처하고 OCR로 숫자를
읽어 기믹 알림을 표시하는 프로그램이다.

다음 경계는 제품 요구사항이며 임의로 완화하면 안 된다.

- 게임 프로세스 메모리, 패킷, 내부 API, 로그 파일을 읽지 않는다.
- DLL 주입, 프로세스 후킹, 입력 자동화, 매크로를 추가하지 않는다.
- 판단 근거는 Windows가 공개 화면에 그린 픽셀과 사용자 설정뿐이다.
- 오버레이는 게임 입력을 가로채지 않아야 한다.
- 전체 화면을 CPU로 반복 복사하지 말고 지정 ROI만 처리한다.
- 장시간 실행 시 작업, 알림, 프레임을 무제한 큐에 쌓지 않는다.
- 성능 최적화를 이유로 위 경계를 넘는 방식을 제안하거나 구현하지 않는다.

게임 약관 허용 여부는 기술 방식만으로 단정하지 않는다. 대상 게임 운영정책과
실제 안티치트 환경 검증이 별도로 필요하다는 안내를 유지한다.

## Current status

- 버전: `0.1.0` 범용 MVP
- 대상: Windows 10 2004 이상, x64
- 스택: C# / .NET 10 / WPF / DXGI Desktop Duplication / Tesseract
- 핵심 콘솔 테스트: 10개
- macOS에서 Windows x64 교차 빌드 및 게시 성공
- Windows 실기기·대상 게임·8시간 soak test는 아직 수행하지 않음
- Inno Setup 스크립트는 있으나 설치 파일은 아직 컴파일하지 않음

현재 Git 저장소에는 최초 커밋이 없을 수 있다. 작업 전에 반드시 `git status`와
`git log`를 확인하고, 사용자 변경을 삭제하거나 초기화하지 않는다.

## Required verification

패키지 복원이 끝난 뒤 일반 검증 명령은 다음과 같다.

```bash
dotnet run --project tests/Overlaid.Core.Tests/Overlaid.Core.Tests.csproj \
  --configuration Release --no-restore --disable-build-servers \
  -p:UseSharedCompilation=false

dotnet build Overlaid.slnx --configuration Release --no-restore \
  --disable-build-servers -p:UseSharedCompilation=false -m:1
```

이 환경에서는 병렬 solution build가 멈춘 적이 있으므로 `-m:1`을 유지한다.
Windows 배포는 Windows PowerShell에서 다음 스크립트를 우선 사용한다.

```powershell
.\scripts\publish-win-x64.ps1
```

변경 범위에 맞는 테스트를 추가한다. `TreatWarningsAsErrors`가 켜져 있으므로
경고 0개를 유지한다. Windows API, WPF, DXGI 변경은 교차 컴파일 성공만으로
런타임 검증 완료라고 기록하지 않는다.

## Architecture rules

- Windows 비종속 로직은 `Overlaid.Core`에 둔다.
- 캡처 구현은 `IRegionCaptureSource` 뒤에 둔다.
- OCR 구현은 `IOcrEngine` 뒤에 둔다.
- 규칙 판정은 `MechanicEngine`, 값 필터는 `ReadingGuard` 책임을 유지한다.
- UI code-behind에 파서나 상태 판정 로직을 새로 넣지 않는다.
- OCR 호출을 추가할 때 fingerprint cache를 우회하지 않는다.
- 캡처 크기 상한은 `CaptureLimits`를 단일 기준으로 사용한다.
- 네이티브 객체와 OCR 엔진은 종료 시 명시적으로 해제한다.
- 설정 모델을 변경하면 `SchemaVersion`과 마이그레이션 필요성을 검토한다.

## Test and documentation rules

- 파서, 필터, 규칙 상태 변경은 `tests/Overlaid.Core.Tests/Program.cs`에 회귀
  테스트를 추가한다.
- 캡처/OCR 통합 변경은 가능하면 replay 이미지 기반 재현 절차를 남긴다.
- 새 설정이나 UI 기능을 추가하면 `README.md` 사용법을 함께 갱신한다.
- 설계 또는 제약이 바뀌면 `docs/ARCHITECTURE.md`와 `docs/HANDOFF.md`를
  함께 갱신한다.
- Windows 검증을 수행하면 `docs/WINDOWS_TEST_CHECKLIST.md` 항목과 측정
  환경·결과를 기록한다.
- 배포 의존성을 변경하면 `THIRD-PARTY-NOTICES.md`를 갱신한다.

## Do not accidentally commit

- `bin/`, `obj/`, `artifacts/`
- 로컬 설정과 로그
- 대상 게임 원본 스크린샷 중 개인정보·채팅이 포함된 파일
- 코드 서명 인증서, 비밀번호, API 키

`eng.traineddata`는 의도적으로 저장소에 포함하는 배포 자산이다. 삭제하거나
다른 모델로 바꿀 때는 OCR 정확도, 라이선스, 게시 결과를 다시 검증한다.
