# BGM Atlas

도깨비의 세계 사운드팀 전용 Windows 프로그램입니다. 배포 ZIP의 압축을 풀고 BGM-Atlas.exe를 실행하세요. Windows Forms 기반으로 PC에서 직접 실행하며 브라우저, 로그인, 동기화가 필요하지 않습니다.

## 사용법

1. 엑셀 불러오기에서 전체 .xlsx 파일을 선택하세요. 사용할 시트, 제목 행, BGM 열과 맵 열을 확인하고 변경 내역을 적용하세요.
2. BGM별 또는 맵별 보기에서 이름을 검색하세요. 항목을 펼친 뒤 사용처를 클릭하면 이름이 복사됩니다. 전체 복사는 한 줄에 하나씩 복사합니다.
3. 엑셀이 최신화되면 다시 불러오세요. 적용한 시트와 열 선택은 다음 가져오기에도 사용됩니다.

목록은 Windows 사용자별로 `%LOCALAPPDATA%\DokkaebiSound\BGMAtlas\atlas-data.xml`에 저장됩니다. 이전 브라우저 기반 버전에서 옮길 때는 처음 한 번 엑셀을 불러오세요.

Windows의 .NET Framework 4.5 이상을 사용합니다. 소스에서 빌드하려면 .NET Framework C# 컴파일러가 있는 Windows에서 build.cmd를 실행하세요. 출력 파일은 dist 폴더에 생성됩니다.
