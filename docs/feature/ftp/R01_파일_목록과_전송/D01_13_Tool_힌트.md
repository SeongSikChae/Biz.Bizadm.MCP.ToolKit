---
상태: 유효
---

# D01_13 Tool 힌트

## 상황

진행 범위 목록에는 "MCP 힌트"만 있었고 Tool마다 어떤 값을 달지는 정하지 않았다. `ftp_upload_file`의 파괴·멱등 힌트와 `ftp_download_file`의 힌트를 정해야 했다. `ftp_download_file`은 `localPath`를 주면 MCP 서버 호스트에 파일을 쓰고, `overwrite`가 true면 그 자리의 파일을 바꾼다. 관련 항목: `R01-R34`, `C01-I4`, `C01-I5`.

## 전제

| 전제 | 출처 | 확인 |
| --- | --- | --- |
| ModelContextProtocol 2.3.1의 `McpServerToolAttribute`는 `ReadOnly`를 환경을 바꾸지 않는지(기본 false), `Destructive`를 환경을 파괴적으로 바꿀 수 있는지(false면 더하기만 함, 기본 true), `Idempotent`를 같은 입력으로 다시 불러도 환경에 더 영향이 없는지(기본 false)로 정의한다 | NuGet 캐시의 `modelcontextprotocol.core/2.3.1/lib/netstandard2.0/ModelContextProtocol.Core.xml` `P:ModelContextProtocol.Server.McpServerToolAttribute.ReadOnly`·`Destructive`·`Idempotent`(이 작업에서 읽음) | 읽음 |
| 이 저장소의 Redmine `download_attachment`는 저장 경로를 받아 MCP 서버 호스트에 저장하면서도 `ReadOnly=true`이고, Redmine `upload_file`, `github_upload_release_asset`, `nuget_push_package`는 `Destructive=false`, `Idempotent=false`다 | `src/Biz.Bizadm.MCP.ToolKit/Tools/Redmine/AttachmentTools.cs` 26·81행, `Tools/GitHub/GitHubReleaseTools.cs` 122행, `Tools/NuGet/NuGetTools.cs` 193행(이 작업에서 읽음) | 읽음 |

## 결정

- `ftp_upload_file`의 파괴 힌트와 멱등 힌트를 정해 `R01-R34`와 `C01-I5`의 힌트에 적는다.
- `ftp_download_file`의 읽기 전용·파괴·멱등 힌트를 정해 `R01-R34`와 `C01-I4`의 힌트에 적는다. `localPath`로 MCP 서버 호스트에 파일을 쓰는 것을 환경 변경으로 본다.

## 이유

- 없음

## 버린 안

- `ftp_upload_file`을 비파괴로 단다(이 저장소의 다른 올리기 Tool과 같다)
- `ftp_upload_file`을 멱등으로 단다
- `ftp_download_file`을 읽기 전용·비파괴로 단다(Redmine `download_attachment`와 같다)
- 이 힌트들을 정하지 않고 구현이 정한다

## 경위

- 없음

## 코드

- `src/Biz.Bizadm.MCP.ToolKit/Tools/Ftp/FtpTools.cs`의 `ListInstances`, `ListDirectory`, `DownloadFile`, `UploadFile`의 `[McpServerTool]` 힌트
