# 창 전환 테스트 결과

2026-12-08에 실제 Windows PC에서 거상 창 3개를 띄우고 비교했다. 출발 창은 파일 탐색기 또는 다른 거상 창이었다. 각 조건에서 1-key(`Alt+백틱`)와 3-key(`Alt+숫자`)를 합쳐 20개 조합을 시험했다. 성공 기준은 대상 거상 창이 전경에 오고 Windows의 키보드 포커스를 받는 것이다.

| 감지 및 활성화 방식 | 파일 탐색기 → 거상 | 거상 → 거상 |
| --- | --- | --- |
| `WM_HOTKEY` + `SetForegroundWindow` 또는 `AttachThreadInput` | 성공 | 단축키 메시지 미수신 |
| `WM_HOTKEY` + 수동 `SC_HOTKEY` | 게임 창 밖에서 요청 생략 | 단축키 메시지 미수신 |
| 폴링 또는 Raw Input + `SetForegroundWindow` | 활성화 거절 | 활성화 거절 |
| 폴링 또는 Raw Input + 수동 `SC_HOTKEY` | 게임 창 밖에서 요청 생략 | 성공 |
| 폴링 또는 Raw Input + `AttachThreadInput` | 성공 | 성공 |
| `WM_SETHOTKEY` 직접 활성화 | 성공 | 성공 |

- 파일 탐색기 → 거상 1번 창과 거상 창 사이의 양방향 테스트에서 각각 20개 중 10개가 성공했다. 두 단축키 모드의 결과는 같았다.
- Windows Sandbox의 모의 게임 창에서는 20개 중 16개가 성공했다. 모의 창에서는 WM_HOTKEY가 감지됐지만, 실제 거상 창이 전경일 때는 등록 성공 후에도 메시지가 들어오지 않았다.
- WinUI의 기본값은 1-key에서 Raw Input + `AttachThreadInput`, 3-key에서 `WM_SETHOTKEY`다. 개발자 도구에서 모드별로 방식을 바꿀 수 있다. 1-key에서 `WM_SETHOTKEY`를 선택하면 다음 슬롯으로 단축키를 다시 연결한다.
- 실제 거상 결과는 비교용 앱에서 얻었다. WinUI에 연결한 구현은 Windows API로 단축키 등록·해제와 두 방식 사이의 전환을 확인했다. 제보자 PC의 재현과 전환 직후 게임의 `Enter` 동작은 미확인이다.
