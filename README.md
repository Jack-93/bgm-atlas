# 도깨비의 세계 · BGM Atlas

도깨비의 세계 사운드팀 전용 Windows 프로그램. 맵 또는 BGM 이름으로 검색하고 사용처를 클릭해 복사합니다.

## 실행

Microsoft Edge가 설치된 Windows에서 BGM-Atlas.exe를 실행합니다. 처음에는 예제 목록이 열립니다. ‘엑셀 불러오기’로 최신 .xlsx 파일을 선택하고 시트와 열을 확인한 뒤 적용하세요. 기존 HTML 버전에서 옮긴 경우에도 최초 한 번 엑셀을 불러오세요.

프로그램은 Edge 앱 창과 전용 로컬 프로필을 사용합니다. 사용자별 데이터 위치는 `%LOCALAPPDATA%\DokkaebiSound\BGMAtlas`입니다. 실행 파일을 교체해도 같은 Windows 사용자의 목록과 열 설정을 다시 사용합니다.

## 빌드

Windows에서 `build.cmd`를 실행하면 .NET Framework C# 컴파일러가 HTML을 포함한 `dist\BGM-Atlas.exe`를 생성합니다. 소스에는 예제 데이터만 포함됩니다.
