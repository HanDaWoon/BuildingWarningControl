# Building Warning Control

Cities: Skylines II에서 **보행자 접근 없음**과 용도 구역 변경에 따른 **철거 대상(Condemned)** 경고가 표시된 건물을 찾아 게임에 재검사를 요청합니다. 도로 연결이나 구역을 고친 뒤 경고가 남았을 때 다시 확인할 수 있습니다. 여전히 조건을 충족하지 못한 건물의 경고는 게임이 유지합니다.

Building Warning Control asks the base game to recheck buildings with **No Pedestrian Access** or zoning-related **Condemned** warnings. The game evaluates the warning again after you correct a connection or zoning problem.

## 동작

- 도시에 들어간 뒤 자동으로 경고를 확인합니다. 게임이 실행되는 동안 10초마다 최대 8건을 재검사하고, 같은 건물의 같은 경고가 남아 있는 동안에는 5분을 두고 재시도합니다.
- 보행 연결은 해당 건물의 보행자 출입구를 다시 검사합니다. 용도 구역은 구역에서 성장한 일반 건물의 구역 조건을 확인합니다.

## 빌드 및 설치

Windows, PowerShell 7, 설치된 Cities: Skylines II가 필요합니다. 게임 버전 1.7.0f1의 어셈블리를 기준으로 확인했습니다.

```powershell
./build.ps1
./verify-mod.ps1
```

게임을 다른 위치에 설치했다면 두 명령에 `-GamePath 'D:\SteamLibrary\steamapps\common\Cities Skylines II'`를 지정하세요. 검증 스크립트는 게임을 실행하거나 도시를 불러오지 않고 재시도 간격, 중복 방지, 도시 전환 시 큐 초기화와 게임 시스템 호출 순서를 확인합니다.

빌드 후 `dist/BuildingWarningControl` 폴더를 `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods` 아래에 복사하고 게임을 시작하세요. 자동 재검사를 끄려면 게임을 종료하고 복사한 모드 폴더를 제거하세요.
