# 브라우저 세션 수명과 호출 규칙

`MainWindow`가 단 하나의 WebView2와 `BrowserSession`, `WebViewManager`를 생성합니다.
WebView2는 창의 `BrowserSurface` 안에 계속 붙어 있고 섹션 전환 시 표시 여부만 바뀝니다.
`BrowserPage`는 첫 브라우저 진입 시 생성되는 도구 모음/즐겨찾기 UI입니다.
페이지 생성 여부는 로그인·게임 실행·WebView2 초기화의 전제 조건이 아닙니다.

## 책임

- `BrowserSession`: UI 스레드 접근, 공유 초기화 Task, Core 준비 상태, 문서 준비 상태,
  크기 조정, 메모리 목표, 프로세스 실패 감지, 취소, 컨트롤 Close.
- `WebViewManager`: 공식 홈페이지 로그인/OTP/게임 실행, 초기 홈페이지 동기화,
  URL/HTML 탐색 요청과 탐색 실패 시 실행 슬롯 정리.
- `BrowserPage`: 창의 매니저 참조를 연결하고 UI 이벤트 구독만 해제합니다.
- `MainWindow.OnClosed`: 페이지 구독 해제 → 매니저 해제 → 세션 해제 → GameStarter 해제.
  트레이 숨김과 섹션 전환은 종료가 아닙니다.

## 홈페이지 인증

[GersangSite](../../GersangStation.Shared/GersangWebsite/GersangSite.cs)가 공식 사이트 경로를 판별하고, [GersangLoginScripts](../../GersangStation.Shared/GersangWebsite/Authentication/GersangLoginScripts.cs)가 로그인 및 OTP 스크립트를 생성합니다. [GersangLoginMessage](../../GersangStation.Shared/GersangWebsite/Authentication/GersangLoginMessage.cs)가 홈페이지 오류 문구를 분류합니다. 문서 유효성 확인과 스크립트 실행, 인증 정보 조회와 사용자 안내는 WinUI가 담당합니다.

[LoginAttempt](../../GersangStation.Shared/GersangWebsite/Authentication/LoginAttempt.cs)는 요청별로 로그인 정보 제출과 OTP 대기·제출 상태를 추적합니다. 최초 확인에서 로그아웃이 확인된 경우에만 로그인 정보를 제출합니다. 제출 후 중간 페이지에서는 결과를 기다리고, 메인 페이지에서도 대상 계정을 확인할 수 없으면 자동 로그인을 중단합니다. 게임 실행 중 메인 이외의 페이지에서 인증이 끝나면 메인에서 같은 계정을 한 번 더 확인합니다.

[LoginFlow](../../GersangStation.Shared/GersangWebsite/Authentication/LoginFlow.cs)는 WinUI의 문서 로드 이벤트마다 다음 동작을 결정합니다. 중간 문서에서 로그인 여부를 확인할 수 없으면 다음 이벤트를 기다립니다. 게임 실행을 위해 계정을 다시 확인한 뒤에는 현재 실행 요청과 로그인 요청이 모두 유효한지 검사합니다.

OTP 입력창은 로그인 요청과 문서 ID별로 관리합니다. 문서를 교체하면 이전 입력창과 카운트다운을 취소하며, 늦게 종료된 입력창은 새 요청에 영향을 주지 않습니다. OTP 제출 후 실패 안내는 제출당 한 번 표시합니다. 새 OTP 문서가 먼저 열렸다면 해당 입력창을 닫고 안내를 마친 뒤 현재 문서에서 다시 입력받습니다. 재입력 시 확인 버튼은 5초 동안 비활성화됩니다.

## 계정 전환

[AccountSessionManager](../../GersangStation.Shared/GersangWebsite/AccountSessions/AccountSessionManager.cs)는 창 수명 동안 거상 쿠키를 계정별로 메모리에 보관하고 전환 순서와 검증 결과를 관리합니다.
[WebViewManager](../GersangStation/Services/WebViewManager.AccountSessions.cs)는 WebView2 어댑터를 통해 쿠키와 저장소를 조작하고, 로그인 표시와 복귀할 페이지를 관리합니다.
웹 페이지 보기와 계정 콤보박스의 명시적 계정 변경은 전환 직전 URL을 다시 열고, 게임 실행은 거상 메인에서 대상 계정을 확인합니다. 페이지 탐색과 새로고침은 로그인 표시를 갱신할 수 있으며 자동 로그인이나 새 실행을 시작하지 않습니다.

계정 전환 중에는 이전 문서를 먼저 벗어나 거상 출처의 사이트 데이터와 쿠키를 정리합니다. 라이브 뒤로·앞으로 목록도 비워 이전 계정 문서가 표시되는 일을 막습니다. 다른 사이트의 쿠키와 저장소, 브라우저의 저장된 방문 기록은 유지합니다. 쿠키 복원 뒤에는 새 공식 페이지의 로그인 표시와 계정 식별자가 함께 확인돼야 그 계정으로 실행을 이어갑니다.

쿠키 복원·로그인·OTP·게임 실행 준비 중에는 계정 변경과 새 실행을 막습니다. 명시적 요청은 앱에서 이미 로그인으로 표시된 계정도 새 공식 페이지에서 확인합니다. 문서를 로드하는 도중 사이트가 자동으로 이동하면 거상 공식 사이트 내에서만 제한적으로 따라갑니다. 첫 페이지에서 로그인 여부를 판정할 수 없으면 같은 쿠키로 공식 메인 경로에서 한 번 더 확인합니다. 사이트가 로그아웃 상태를 확인하면 해당 계정의 보관 쿠키를 폐기하고, 명시적 요청을 처리하는 중이면 기존 로그인 흐름으로 이어갑니다. 판정할 수 없거나 네트워크 오류가 나면 보관 쿠키를 유지합니다.

## 상태와 비동기 작업

`Created → Initializing → Ready` 또는 `Faulted`; 최종 종료는 `Disposed`입니다.
초기화는 생성자에서 시작하지 않으며, 시작 시 또는 명시적 브라우저 명령에서 동일한 Task를 기다립니다.
초기화 실패 원인은 보존하고 기존 상세 오류 처리기로 보고합니다. 실패한 초기화를 암묵적으로 반복하지 않습니다.

Core 준비와 DOM 준비는 다릅니다. 로그인 스크립트는 DOM이 준비된 후에만 실행합니다.
쿠키/로그인 스크립트/OTP dialog await 뒤에는 NavigationId를 검사해 이전 문서 결과로 현재 상태를 덮어쓰지 않습니다.
탐색을 발생시키는 최종 스크립트는 정상적으로 문서를 바꿀 수 있으므로 재실행하지 않습니다.

초기 홈페이지 동기화 전 URL/HTML 이동은 마지막 요청 하나를 보관합니다.
홈페이지 탐색 실패 시에도 요청을 풀어 도움말과 로컬 HTML 표시가 막히지 않게 합니다.
로그인/게임 실행 명령은 화면 탐색 요청처럼 덮어쓰거나 장애 후 자동 재생하면 안 됩니다.
이벤트 기반 로그인 흐름은 자기 자신을 다시 호출하므로 전체 흐름을 하나의 semaphore로 잠그면 안 됩니다.

자동 활성화 새로고침은 준비된 유휴 문서에만 적용하고, 수동 새로고침은 초기화 Task를 기다립니다.
메모리 목표는 초기화 전에도 저장하며 Core가 준비된 뒤 적용합니다.
세션 종료/프로세스 실패 시 소켓과 스크립트 대기를 취소합니다.

## 복구 범위

GPU/utility 장애는 WebView2 런타임의 자동 복구에 맡깁니다.
브라우저/주 렌더러 프로세스 종료는 한 번 보고하고 진행 중 로그인/게임 실행을 취소합니다.
현재는 앱 재시작으로 복구합니다. 컨트롤 자동 재생성이나 로그인 자동 재시도는 구현하지 않았습니다.
렌더러 무응답은 진단 로그만 남깁니다.

참조: [초기화](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/webview2),
[UI 스레드 및 재진입](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/threading-model),
[프로세스 실패](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/process-related-events).
