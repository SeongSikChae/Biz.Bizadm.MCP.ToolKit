---
출처: R01-R1~R01-R3, R01-R8~R01-R32, R01-R34~R01-R40, R01-R42~R01-R44, R01-R46~R01-R50, R01-R52, R01-R55, R01-R57, R01-R59, R01-R60, D01_01~D01_09, D01_11~D01_13
상태: 진행
태스크 검토: 끝남(1회차, 2026-12-10)
구현 후 검토: 끝남(1회차, 2026-12-10)
---

# T01_01 FTP Tool 구현

## 읽을 것

- 요구사항: `R01-R1`~`R01-R3`, `R01-R8`~`R01-R32`, `R01-R34`~`R01-R40`, `R01-R42`~`R01-R44`, `R01-R46`~`R01-R50`, `R01-R52`, `R01-R55`, `R01-R57`, `R01-R59`, `R01-R60`(유효한 48개 모두)
- 수용 기준: `R01-A1`~`R01-A3`, `R01-A9`~`R01-A33`, `R01-A35`~`R01-A41`, `R01-A43`~`R01-A45`, `R01-A47`~`R01-A52`, `R01-A54`, `R01-A58`, `R01-A60`, `R01-A62`, `R01-A63`(유효한 49개 모두)와 수용 기준 절 머리의 `remotePath` 전제
- 결정: `D01_01`~`D01_09`, `D01_11`~`D01_13`(`D01_10`은 폐기한 요구의 결정, `D01_14`는 폐기한 결정이라 구현할 것이 없다)
- 계약: `C01` 공통 절, `C01-E1`, `C01-E2`, `C01-I1`~`C01-I5`
- 스펙 "전제" 표와 각 결정 문서의 "전제" 표(라이브러리 동작)

## 고칠 파일

- `Directory.Packages.props`: `<PackageVersion Include="FluentFTP" Version="55.1.0" />` 추가
- `src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj`: `<PackageReference Include="FluentFTP" />` 추가
- `src/Biz.Bizadm.MCP.ToolKit/FtpMcpServerBuilderExtensions.cs`(새 파일): `WithFtpTools`와 등록 검증
- `src/Biz.Bizadm.MCP.ToolKit/Ftp/`(새 폴더): `FtpOptions.cs`, `FtpInstance.cs`, `FtpNameEncoding.cs`(공개 형식), FTP 라이브러리 호출을 감싼 형식(`IFtpSession.cs`, `IFtpSessionFactory.cs`, `FluentFtpSessionFactory.cs`, `FtpReplyException.cs`)
- `src/Biz.Bizadm.MCP.ToolKit/Tools/Ftp/FtpTools.cs`(새 파일): 네 Tool
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/Ftp/`(새 폴더): 가짜 세션·팩터리(`FakeFtpSessionFactory.cs`)와 시험 클래스(아래 검증 방법 표의 클래스)
- `ReadMe.md`: `### FTP Tool 등록` 절, 제공 Tool 표 한 줄, `### FTP — Tools.Ftp.FtpTools` 절
- `docs/feature/ftp/R01_파일_목록과_전송/R01_파일_목록과_전송.md`: 검증 뒤 요구사항 상태, 수용 기준 "최신 검증", "지금 동작", 번호 대장(spec-driven 4절 문서 맞춤)
- `docs/feature/ftp/R01_파일_목록과_전송/C01_계약.md`: 검증 뒤 항목 상태와 각 항목의 "코드" 칸
- `docs/feature/ftp/R01_파일_목록과_전송/D01_01`~`D01_09`, `D01_11`~`D01_13`: "코드" 절
- `docs/feature/ftp/R01_파일_목록과_전송/V01_01_FTP_Tool_구현.html`(새 파일): 검증 보고서

## 할 일

스펙이 정하지 않은 것(인스턴스 값·`instance`의 앞뒤 공백 처리, `Instances`의 null 항목, 스페이스가 아닌 공백 문자, 임시 이름에 파일이 이미 있는 경우, 여러 오류가 함께 맞을 때 어느 오류를 낼지)은 아래 구현이 따로 처리하지 않고, 시험하지 않는다.

### 단계 1: 패키지 참조

- 위 "고칠 파일"의 두 줄을 더한다. FluentFTP 55.1.0은 55.1 줄의 최신 패치이고 알려진 취약점·deprecated가 없다(`nuget_list_versions`·`nuget_check_vulnerabilities`, 2026-12-09).

확인: `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`가 경고 0개, 오류 0개

### 단계 2: 옵션·인스턴스·등록 (`C01-E1`, `C01-I1`, `R01-R1`, `R01-R2`, `D01_02`, `D01_06`, `D01_12`)

- `Biz.Bizadm.MCP.ToolKit.Ftp` 네임스페이스에 `FtpOptions`(`IList<FtpInstance> Instances`), `FtpInstance`(`C01-E1` 필드 표의 이름·형 그대로: `Name`, `Host`, `Port`(`int?`), `User`, `Password`, `NameEncoding`(`FtpNameEncoding?`), `Description`), `public enum FtpNameEncoding { Utf8, Cp949 }`을 둔다. 공개 형식·멤버에 XML 주석을 단다(`GenerateDocumentationFile`).
- `WithFtpTools(this IMcpServerBuilder builder, Action<FtpOptions> configure)`: `builder`·`configure`가 null이면 `ArgumentNullException`. `configure`를 부른 뒤 검증하고, 받은 값으로 새 `FtpInstance`를 만들어 새 `FtpOptions`에 담아 등록한다(`C01-E1` 불변 조건: 등록 뒤 소비 코드가 원래 객체를 바꿔도 영향 없음). 값은 바꾸지 않고 받은 그대로 복사한다. `IFtpSessionFactory`로 `FluentFtpSessionFactory`를 싱글턴 등록하고 `builder.WithTools<FtpTools>()`를 부른다.
- 검증(`C01-E1` 제약. 모두 `ArgumentException`, 메시지에 `Password` 값을 넣지 않는다. `NuGetMcpServerBuilderExtensions`의 `RejectControl`처럼 값 대신 속성 이름만 쓴다):
  - 인스턴스가 하나도 없음(`McpRelayValidation.RequireInstances("FTP", ...)` 재사용 가능)
  - `Name`: null이거나 빈 문자열, 대소문자 무시(`StringComparer.OrdinalIgnoreCase`) 중복
  - `Host`: null이거나 빈 문자열, 제어 문자(`char.IsControl`) 있음, `Uri.CheckHostName` 결과가 `UriHostNameType.Unknown`
  - `Port`: 값이 있고 1~65535 밖
  - `User`, `Password`: null이거나 빈 문자열, 제어 문자 있음
  - `NameEncoding`: 값이 있고 `Enum.IsDefined`가 false
- `WithFtpTools` XML 주석에 네 Tool 이름과 예외 조건을 적는다.

확인: 단계 9의 `FtpRegistrationTests`가 통과

### 단계 3: FTP 라이브러리 호출을 감싼 형식 (`R01-R3`, `R01-R8`~`R01-R10`, `R01-R26`, `R01-R27`, `R01-R30`, `R01-R57`, `D01_06`, `D01_07`, `D01_09`, `D01_11`)

시험은 이 형식의 가짜로 한다(`D01_07`). 시험 안에 가짜 FTP 서버를 두지 않는다.

- `internal interface IFtpSessionFactory { Task<IFtpSession> ConnectAsync(FtpInstance instance, CancellationToken cancellationToken); }`
- `internal interface IFtpSession : IAsyncDisposable`. 멤버:
  - `Encoding Encoding { get; }`: 접속한 뒤 그 접속에서 쓰는 인코딩
  - `string WorkingDirectory { get; }`: 로그인한 뒤의 기본 폴더(접속 직후 `GetWorkingDirectory`로 한 번 읽은 값)
  - `Task<bool> DirectoryExistsAsync(string path, CancellationToken)`, `Task<bool> FileExistsAsync(string path, CancellationToken)`
  - `Task<IReadOnlyList<FtpListItem>> ListAsync(string path, CancellationToken)`
  - `Task DownloadAsync(string path, Stream destination, CancellationToken)`
  - `Task UploadAsync(Stream source, string path, CancellationToken)`
  - `Task RenameAsync(string from, string to, CancellationToken)`, `Task DeleteFileAsync(string path, CancellationToken)`
  - `(string Code, string Message) LastReply { get; }`: 마지막 서버 응답
- `internal sealed class FtpReplyException(string code, string replyMessage) : Exception`: 서버가 거부·실패 응답을 준 실패. Tool은 이 예외의 요약을 `<code> <replyMessage>`로 쓴다.
- `FluentFtpSessionFactory`(FluentFTP `AsyncFtpClient` 사용):
  - `internal static AsyncFtpClient CreateClient(FtpInstance instance)`: `new AsyncFtpClient(Host, User, Password, Port ?? 21, config)`(`R01-R3`). `config = new FtpConfig { SanitizeTraversal = false }`(`R01-R57`, `D01_09`). `FtpConfig`의 다른 값(데이터 연결 방식, 시간 초과, 재시도, `SanitizeMode`·`SanitizeUrlEncoding`·`SanitizeControlChars`·`SanitizeUnicodeSpoofing`·`SanitizeMultiline`)은 바꾸지 않는다(`DataConnectionType` 기본 `AutoPassive`, 스펙 전제 · `R01-R9`, `D01_02`, `D01_09`). `NameEncoding`이 `Utf8`이면 `client.Encoding = new UTF8Encoding(false)`, `Cp949`면 `client.Encoding = CodePagesEncodingProvider.Instance.GetEncoding(949)`, 없으면 `Encoding`을 건드리지 않는다(`R01-R26`, `R01-R27`, `D01_06` 전제). `Encoding.RegisterProvider`는 부르지 않는다(`R01-R30`).
  - 전송 형식은 라이브러리 기본(전송 전 `TYPE I`, 스펙 전제)을 바꾸지 않고, 내용 바이트를 변환하지 않는다(`R01-R10`).
  - `ConnectAsync`: `CreateClient` → `Connect` → `GetWorkingDirectory`. 실패하면 클라이언트를 해제하고 예외를 올린다.
  - 세션 `DisposeAsync`는 클라이언트를 해제해 접속을 끊는다(`R01-R8`).
  - `ListAsync`: `GetListing(path, cancellationToken)`(옵션 없음. `LIST`에 `-a`를 붙이지 않는다, `D01_05` 전제). 부른 뒤 `LastReply.Success`가 false면 `FtpReplyException(LastReply.Code, LastReply.Message)`(`D01_05` 전제: `LIST`를 `550`으로 거부해도 예외 없이 항목 0개를 주고 `LastReply`에 `550`이 남는다).
  - `DownloadAsync`: `DownloadStream(destination, path, ...)`. 결과가 false면 `FtpReplyException(LastReply...)`(진단: 전송 중 끊김에서 `DownloadStream`은 false를 준다). `DownloadBytes`는 쓰지 않는다(끊김에서 받은 일부를 오류 없이 준다).
  - `UploadAsync`: `UploadStream(source, path, FtpRemoteExists.NoCheck, createRemoteDir: false, ...)`(원격 폴더를 만들지 않음 `R01-R25`, 임시 이름은 호출마다 새 GUID라 미리 있는지 확인하지 않음. `NoCheck`는 서버에 있는지 확인하지 않는 값, `FluentFTP.xml` `UploadStream`의 `existsMode` 설명). `Failed`면 `FtpReplyException(LastReply...)`(`D01_08`).
  - `RenameAsync`: `Rename(from, to)`(사전 확인·대상 삭제 없음, `D01_08` 전제). `MoveFile`은 쓰지 않는다.
  - 모든 메서드: FluentFTP가 낸 예외의 `InnerException` 사슬에 `FtpCommandException`이 있으면 `FtpReplyException(그 CompletionCode, 그 Message)`로 바꿔 던지고, 없으면 받은 예외를 그대로 던진다.
- `CancellationToken`은 그대로 넘긴다.

확인: 단계 9의 `FtpClientFactoryTests`가 통과하고 빌드 경고 0개

### 단계 4: 네 Tool의 공통 처리 (`C01` 공통, `R01-R12`, `R01-R13`, `R01-R28`, `R01-R31`, `R01-R32`, `R01-R39`, `R01-R55`, `R01-R57`, `R01-R59`, `R01-R60`, `D01_09`, `D01_12`)

- `Biz.Bizadm.MCP.ToolKit.Tools.Ftp.FtpTools`(`[McpServerToolType] public sealed class`): 공개 생성자 `(IServiceProvider services)`는 `FtpOptions`와 `IFtpSessionFactory`를 DI에서 받는다. 시험용 `internal` 생성자 `(FtpOptions options, IFtpSessionFactory factory, Func<Guid>? newGuid = null)`(임시 이름의 GUID를 시험에서 정하려고. 기본은 `Guid.NewGuid`).
- Tool 메서드는 `async Task<string>`(`ftp_list_instances`만 `string`)이고 입력은 nullable 기본값 `null`(`overwrite`는 `bool? = null`)로 받는다. 입력 이름은 `C01` 입력 표의 이름 그대로 C# 매개변수 이름으로 쓴다(진단: 매개변수 이름이 입력 스키마 속성 이름이 된다). 모든 오류는 `McpException`으로 던진다.
- 준 입력(`C01` 공통): `instance`·`remotePath`·`localPath`는 null이거나 `value.Trim(' ').Length == 0`이면 주지 않은 것으로 본다(스페이스 U+0020만 뗀다). `content`·`contentBase64`는 null이 아니면 준 것이다(`R01-R48`).
- 인스턴스 찾기(`R01-R12`, `D01_12`): `instance`를 주지 않았으면 `instance is required. Registered instances: <등록 이름을 ", "로 이음>`, 받은 값 그대로 대소문자 무시(`StringComparer.OrdinalIgnoreCase`)로 찾지 못하면 `Unknown FTP instance '<받은 instance>'. Registered instances: ...`. 접속하기 전에 한다. 찾은 뒤 오류 메시지의 `<인스턴스>` 자리에는 찾은 인스턴스의 `Name`을 쓴다(`R01-R55`).
- 입력 검사(`R01-R13`, `C01` 공통·각 인터페이스의 입력 오류 표): 모든 입력 검사를 마친 뒤에만 로컬 파일과 서버에 접근한다. `localPath` 형태는 `NuGetPackageFile.IsLocalAbsolute(path, OperatingSystem.IsWindows())`와 같은 규칙으로 보고(필요하면 공용 위치로 옮기지 않고 같은 규칙을 FTP 쪽에서 부른다), 어기면 `localPath must be an absolute local file path; UNC and device paths are not allowed.`
- 정리한 경로(`R01-R59`, `C01` 공통): 받은 `remotePath`에서 `\`를 `/`로 바꾸고 잇단 `/`를 하나로 줄인 뒤, 앞뒤 스페이스와 끝의 `/`(경로가 `/` 하나뿐이면 남김)를 더 뗄 것이 없을 때까지 뗀다. `.`·`..` 조각과 `..`가 든 이름은 그대로 둔다(`R01-R57`).
- 정리한 전체 경로(`R01-R39`, `C01` 공통): 접속한 뒤, 정리한 경로가 `/`로 시작하면 그 값, 아니면 `session.WorkingDirectory`와 정리한 경로를 사이에 `/`가 하나만 오게 잇는다(`/home/u` + `sub` → `/home/u/sub`, `/` + `a.txt` → `/a.txt`). 세션에 넘기는 원격 경로, 상위 폴더, 임시 이름은 모두 이 값에서 만든다(`D01_09`).
- 인코딩 검사(`R01-R28`, `D01_06` "구현 방법은 태스크에서 정한다"): 접속한 뒤, 경로를 담은 호출을 하기 전에 `session.Encoding`을 `Clone()`해 `EncoderFallback = EncoderFallback.ExceptionFallback`으로 바꾸고 정리한 전체 경로를 `GetBytes`한다. `EncoderFallbackException`이면 `remotePath cannot be encoded in <이름>.`(코드 페이지 65001 → `UTF-8`, 949 → `CP949`, 20127 → `ASCII`). 진단: 이 방법으로 ASCII는 한글에서 예외가 난다.
- 거부 문자 검사(`R01-R60`, `C01` 공통 거부 문자): 접속한 뒤, 경로를 담은 호출을 하기 전에 정리한 경로에 `C01` 공통의 거부 문자가 있으면 공통 FTP 오류로 끝낸다. 요약은 `remotePath contains a character that is not allowed.`다. 시스템이 직접 검사하므로 라이브러리 경로 검사(`FtpSanitizeException`)에 기대지 않는다.
- FTP 오류(`R01-R31`, `C01` 공통 FTP 오류): 접속 뒤 실패는 `FTP '<인스턴스>' <동작> <받은 remotePath> failed: <요약>`(`ftp_list_directory`에서 `remotePath`를 주지 않았으면 `FTP '<인스턴스>' list failed: <요약>`). `<요약>`은 `FtpReplyException`이면 `<code> <replyMessage>`, 그 밖의 예외는 받은 예외의 `Message`. `OperationCanceledException`은 바꾸지 않고 올린다.
- 로컬 입출력 예외: 로컬 파일을 만들거나 쓰거나 옮기거나 열 때 나는 `IOException`(그 파생 형식 포함)과 `UnauthorizedAccessException`이다. 아래 단계의 로컬 쓰기·읽기 오류는 둘 다 잡는다.
- 비밀번호(`R01-R32`): 결과·오류 메시지를 만들 때 인스턴스의 `Password`·`User`를 넣지 않는다.
- 접속 수명(`R01-R8`, `D01_11`): 세 Tool은 호출마다 `await using IFtpSession session = await _factory.ConnectAsync(...)`로 접속하고 끝나면 해제한다. `ftp_list_instances`는 접속하지 않는다.

확인: 단계 9의 `FtpCommonTests`가 통과

### 단계 5: `ftp_list_instances`, `ftp_list_directory` (`C01-I2`, `C01-I3`, `C01-E2`, `R01-R11`, `R01-R14`~`R01-R16`, `R01-R29`, `R01-R36`, `D01_05`)

- `ftp_list_instances`(`ListInstances`): 인스턴스마다 `{"name","description","host","port","nameEncoding"}`를 담은 JSON 배열. `port`는 `Port ?? 21`, `nameEncoding`은 `Utf8`·`Cp949`·`Auto`. 사용자·비밀번호는 넣지 않는다.
- `ftp_list_directory`(`ListDirectory`, 입력 `instance`, `remotePath`): 인스턴스·입력 검사 → 접속 → 대상 경로(`remotePath`를 주었으면 정리한 전체 경로와 그 인코딩·거부 문자 검사, 주지 않았으면 `session.WorkingDirectory`) → `DirectoryExistsAsync`가 false면 `session.LastReply`로 FTP 오류(`R01-R16`, 진단: `DirectoryExists`는 `CWD`가 거부되면 false를 주고 `LastReply`에 그 응답이 남으며, 성공하면 원래 폴더로 `CWD`해 돌아온다) → `ListAsync`.
- 항목 변환(`C01-E2`): `Name`이 `.`·`..`인 항목은 뺀다. 순서는 받은 순서 그대로. `name` = `Name`(라이브러리가 디코딩한 값 그대로, `R01-R29`), `path` = `FullName`, `type` = `File`→`file`, `Directory`→`directory`, `Link`→`link`, `size` = `Size`가 0 이상이면 그 값, 아니면 null(`R01-R36`, 라이브러리는 크기가 없으면 -1), `modified` = `Modified`가 `DateTime.MinValue`면 null, 아니면 `Modified.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)`(시간대 변환 없음, `R01-R15`). 개수 상한 없음.

확인: 단계 9의 `FtpListInstancesTests`, `FtpListDirectoryTests`가 통과

### 단계 6: `ftp_download_file` (`C01-I4`, `R01-R17`~`R01-R21`, `R01-R38`, `R01-R44`, `R01-R46`, `R01-R47`, `R01-R50`, `D01_03`, `D01_04`, `D01_08`)

- 입력: `instance`, `remotePath`(필수), `localPath`, `overwrite`.
- 접속 전(`localPath`를 주었을 때. 여러 접속 전 오류가 함께 맞을 때 어느 것을 먼저 낼지는 승인된 문서가 정하지 않기로 했으므로 시험하지 않는다, `D01_04` 버린 안):
  - `full = Path.GetFullPath(localPath)`. `Directory.Exists(full)`이면 `localPath is a directory.`(`R01-R50`)
  - `File.Exists(full)`이고 `overwrite`가 true가 아니면 `localPath already exists. Set overwrite=true to replace it.`(`R01-R20`)
  - `full`의 상위 폴더(`Path.GetDirectoryName(full)`)가 `Directory.Exists`로 없으면(그 자리에 폴더 대신 파일이 있어도 같다) `localPath could not be written: <예외 메시지>`(`R01-R38`, `D01_04`: 임시 파일 만들기 단계의 로컬 쓰기 오류와 같은 오류). `<예외 메시지>`는 이 경우에만 임시 파일 경로를 `FileMode.CreateNew`로 열어 본 예외의 메시지다(상위 폴더가 없어 아무것도 생기지 않는다).
  - 임시 파일은 여기서 만들지 않는다. 접속 전에 나는 로컬 오류는 `R01-R20`의 접속 전 경우, `R01-R38`, `R01-R50`뿐이고 그 밖의 로컬 파일 오류는 접속한 뒤 난다(`C01-I4`). `R01-R44`는 임시 파일을 만드는 때를 정하지 않는다.
- 접속 → 정리한 전체 경로와 인코딩·거부 문자 검사 → (`localPath`를 주었으면) 임시 파일 `<full의 폴더>/~ftp-<newGuid().ToString("N")>.tmp`를 `FileMode.CreateNew`로 만든다(`R01-R44`, `D01_08`). 만들 때의 로컬 입출력 예외(단계 4)는 `localPath could not be written: <예외 메시지>`(`C01-I4`, 접속한 뒤). 접속 실패나 인코딩·거부 문자 오류로 끝나면 임시 파일은 생기지 않는다 → `DownloadAsync`. 받는 곳:
  - `localPath`가 없으면 5,242,880바이트를 넘게 쓰려 하면 내부 예외를 던지는 메모리 스트림. 그 예외가 예외 사슬에 있으면 `FTP '<인스턴스>' download <remotePath> failed: file is larger than 5242880 bytes. Provide localPath to save on the MCP server host.`(`R01-R18`. 진단: FluentFTP는 받는 스트림의 예외를 `FtpException`의 `InnerException`으로 올리고 다시 접속하지 않는다)
  - `localPath`가 있으면 임시 파일과, 5,242,880바이트까지만 모으는 메모리 버퍼에 함께 쓴다. 임시 파일 쓰기의 로컬 입출력 예외(단계 4)는 로컬 쓰기 오류로 알아볼 수 있게 감싸 `localPath could not be written: <예외 메시지>`로 보고한다(소켓 쪽 `IOException`과 섞이지 않게).
- 받은 뒤 임시 파일을 닫고 `File.Move(temp, full, overwrite: overwrite == true)`(`R01-R44`, `R01-R21`). `overwrite`가 true가 아닌데 옮길 때 `full`에 파일이 있으면 `R01-R20`과 같은 메시지(`D01_08`), 그 밖의 로컬 입출력 예외(단계 4. 읽기 전용·잠김·폴더가 된 경우 등)는 `localPath could not be written: <예외 메시지>`(`C01-I4`). `localPath`의 기존 파일은 바꾸지 않는다(`R01-R46`).
- 임시 파일을 만든 뒤 어느 단계든 실패하면 임시 파일을 지우고, 지우기도 실패하면 오류 메시지 뒤에 `; temporary file <임시 경로> could not be deleted: <예외 메시지>`(`R01-R47`).
- 결과(`C01-I4` 출력): `localPath`를 주었으면 `savedPath` = `full`(`R01-R19`), 받은 내용이 5,242,880바이트 이하면 엄격한 UTF-8(`new UTF8Encoding(false, true)`) 디코딩이 성공할 때 `text`, 실패할 때 `contentBase64`(`R01-R17`, 확장자·`NameEncoding`과 상관없음). 없는 필드는 JSON에 넣지 않는다.

확인: 단계 9의 `FtpDownloadTests`가 통과

### 단계 7: `ftp_upload_file` (`C01-I5`, `R01-R22`~`R01-R25`, `R01-R37`, `R01-R40`, `R01-R42`, `R01-R43`, `R01-R48`, `R01-R49`, `R01-R52`, `D01_03`, `D01_04`, `D01_08`, `D01_09`)

- 입력: `instance`, `remotePath`(필수), `content`, `contentBase64`, `localPath`, `overwrite`. 셋(`content`, `contentBase64`, `localPath`) 가운데 준 것이 정확히 하나가 아니면 `Provide exactly one of content, contentBase64, or localPath.`
- 접속 전 내용 준비(`R01-R22`, `R01-R48`): `content`는 `new UTF8Encoding(false).GetBytes`(5,242,880바이트를 넘으면 `content exceeds 5242880 bytes.`), `contentBase64`는 `Convert.TryFromBase64String`(실패하면 `contentBase64 is not valid base64.`, 디코딩한 바이트가 5,242,880을 넘으면 `contentBase64 exceeds 5242880 bytes.`. 빈 문자열은 0바이트), `localPath`는 `full = Path.GetFullPath(localPath)`의 `File.Exists(full)`가 false면 `localPath was not found: <localPath>`(`R01-R52`. 그 경로가 폴더여도 파일이 없는 것으로 본다).
- 접속 → 정리한 전체 경로 `full`(`R01-R39`)과 인코딩·거부 문자 검사 → 상위 폴더(`full`의 마지막 `/` 앞, 없으면 `/`)를 `DirectoryExistsAsync`로 보고 없으면 `FTP '<인스턴스>' upload <remotePath> failed: remote directory does not exist.`(`R01-R25`, 임시 이름으로 올리기 전).
- `overwrite`가 true가 아니면 `FileExistsAsync(full)`가 true일 때 `FTP '<인스턴스>' upload <remotePath> failed: remote file already exists. Set overwrite=true to replace it.`(`R01-R23`).
- `localPath`를 주었으면 이때 파일을 연다. 여는 로컬 입출력 예외(단계 4)는 `localPath could not be read: <예외 메시지>`(`C01-I5`: 접속한 뒤 난다). 열어 둔 파일 스트림을 그대로 올린다(크기 상한 없음, 0바이트 허용 `R01-R37`).
- 임시 이름 `temp = full + "." + newGuid().ToString("N") + ".tmp"`(`R01-R40`) → `UploadAsync(내용, temp)` → `RenameAsync(temp, full)`(기존 파일을 먼저 지우지 않는다, `R01-R24`, `R01-R42`).
- 올리기나 이름 바꾸기가 실패하면: 올리기 실패였으면 상위 폴더를 다시 보고 없으면 `R01-R25` 메시지(지우기 실패 문구를 덧붙이지 않는다, `R01-R43`, `D01_08`), 아니면 FTP 오류. FTP 오류이면 `DeleteFileAsync(temp)`를 보내고, 지우기도 실패하면 메시지 뒤에 `; temporary file <temp> could not be deleted: <요약>`(`R01-R43`, 요약은 공통 FTP 오류 규칙). `remotePath`의 파일은 건드리지 않는다(`R01-R42`).
- 결과(`R01-R49`): `{"remotePath": full, "size": 올린 바이트 수}`.

확인: 단계 9의 `FtpUploadTests`가 통과

### 단계 8: 힌트와 설명 (`R01-R34`, `D01_13`)

- `ftp_list_instances`: `ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false`
- `ftp_list_directory`: `ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true`
- `ftp_download_file`: `ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = true`
- `ftp_upload_file`: `ReadOnly = false, Idempotent = false, Destructive = true, OpenWorld = true`
- 각 Tool과 입력의 `[Description]`에 `C01` 입력 표의 뜻(필수 여부, 생략 시 동작, 5MiB 상한, 상대 경로 기준, `localPath`는 MCP 서버 호스트 경로)과 반환 모양을 적는다.

확인: 단계 9의 `FtpRegistrationTests#WithFtpTools_ToolAnnotationsMatchSpec`이 통과

### 단계 9: 시험

- `tests/Biz.Bizadm.MCP.ToolKit.Tests/Ftp/FakeFtpSessionFactory.cs`: `IFtpSessionFactory`·`IFtpSession`의 가짜. 메모리의 파일(경로 → 바이트)·폴더 집합·기본 폴더(`WorkingDirectory`)·`Encoding`을 갖고, 경로는 받은 문자열 그대로 키로 쓴다. 접속 수, 세션 해제 여부, 경로를 담은 호출(메서드 이름과 경로), 업로드한 임시 이름을 기록한다. 시험마다 접속 실패 예외, `ListAsync`가 줄 `FtpListItem` 목록, `DirectoryExistsAsync`가 false일 때의 `LastReply`, 올리기 실패(데이터 일부를 임시 파일에 남긴 뒤 `FtpReplyException`), 이름 바꾸기 거부, 지우기 실패, 다운로드 중 콜백(스트림에 일부를 쓴 뒤 예외, `localPath`에 파일 만들기, 임시 파일 읽기 전용으로 바꾸기, 시험 폴더의 파일 목록 기록)을 정할 수 있게 한다. 이름 바꾸기는 기본적으로 대상이 있어도 덮어쓴다.
- 시험 클래스(MSTest, `TestContext.CancellationToken`): `FtpRegistrationTests`, `FtpClientFactoryTests`, `FtpCommonTests`, `FtpListInstancesTests`, `FtpListDirectoryTests`, `FtpDownloadTests`, `FtpUploadTests`. 메서드와 넣는 값은 아래 검증 방법 표대로 만든다. 로컬 파일 시험은 시험마다 `Path.Combine(Path.GetTempPath(), "ftp-test-" + Guid.NewGuid().ToString("N"))` 폴더를 만들어 쓰고 끝에 지운다(읽기 전용 속성은 지우기 전에 되돌린다). 등록 인스턴스의 비밀번호는 `pw-SECRET-9`, 사용자는 `user-SECRET-7`처럼 검색할 수 있는 시험 값을 쓴다.

확인: `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj`가 실패 0으로 끝 코드 0

### 단계 10: README (`R01-R35`)

- `## 사용법`의 `### NuGet Tool 등록` 절 뒤, `## 제공 Tool` 앞에 `### FTP Tool 등록`: 소개 한 줄(평문 FTP만, FTPS·SFTP 없음), `WithFtpTools` 등록 예시(`FtpInstance { Name, Host, User, Password, NameEncoding, Description }`, 값은 `<user>`·`<password>` 같은 자리 표시), `C01-E1` 필드마다 설명이 있는 옵션 표(`Name`, `Host`, `Port`, `User`, `Password`, `NameEncoding`, `Description`과 각 제약), 비밀번호 암복호는 소비 서버 책임이라는 문장, 인스턴스는 1개 이상이고 기본 인스턴스가 없다는 것
- `## 제공 Tool` 표의 `NuGet 피드 (REST)` 줄 다음에 `| FTP | \`Tools.Ftp.FtpTools\` | \`WithFtpTools(...)\` | 4 |`
- `### NuGet 피드 (REST) — Tools.NuGet.NuGetTools` 절 뒤, `## 빌드·테스트` 앞에 `### FTP — \`Tools.Ftp.FtpTools\``: Tool·파라미터·힌트·반환 표(네 줄, `C01-I2`~`C01-I5`와 같게), 파라미터 설명(상대 경로 기준, `localPath` 형태, 5MiB 상한, 정확히 하나, `overwrite` 기본 false), 오류 형식(`C01` 공통 오류와 각 오류 표), 임시 이름(`R01-R40`, `R01-R44`)

확인: 검증 방법 표 `R01-A36`의 순서대로 검색

### 단계 11: 검증과 문서 맞춤

- 검증 방법 표대로 확인하고 `V01_01_FTP_Tool_구현.html`에 적는다. 통과한 기준의 "최신 검증", 요구사항·계약 상태, `C01` "코드" 칸, 결정 문서 "코드" 절, 스펙 "지금 동작"(새 Tool이므로 "없음(새 Tool)"을 지금 동작으로 바꿀지 포함), 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절).

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

- 실제 FTP 서버가 있어야 판정되는 기준(`D01_07`의 목록: `R01-A3`, `R01-A9`, `R01-A10`, `R01-A11`, `R01-A15`, `R01-A16`, `R01-A17`, `R01-A25`, `R01-A27`~`R01-A30`, `R01-A32`, `R01-A40`, `R01-A41`, `R01-A60`, `R01-A62`, `R01-A63`)은 새 버전이 배포된 Bizadm MCP 서버, 그 서버에 등록한 실제 FTP 인스턴스·계정, 서버의 명령·접속 기록이 있어야 한다. 이 태스크를 고친 때(2026-12-10)에는 셋 다 확인되지 않았다(이 PC에 21번 포트 LISTEN 없음, 이 세션의 Bizadm MCP 도구에 `ftp_` 도구 없음). 갖추지 못하면 그 기준은 미확인으로 남는다. `R01-A25`·`R01-A41`의 원격 파일이 있는 경우(같은 이름 파일 위로 이름 바꾸기를 받는 서버), `R01-A28`·`R01-A29`의 FEAT에 UTF8이 없는 서버, `R01-A30`(디코딩할 수 없는 이름)은 그런 서버가 없으면 미확인으로 남는다.
- 가짜 세션은 라이브러리의 실제 동작을 대신하지 않는다. 단위 시험이 통과해도 다음이 짐작과 다르면 실제 사용에서 틀린다. 실제 서버 확인 행에서 드러난다.
  - `GetListing`이 `LIST` 거부를 예외 없이 빈 목록으로 주는 동작(`D01_05` 전제)을 `LastReply`로 잡지 않으면 권한 없는 폴더가 빈 목록으로 보인다. `R01-A17`·`R01-A32`의 실제 서버 행, 그리고 단계 3 코드에서 `ListAsync`가 `LastReply.Success`를 보는지로 확인한다.
  - `DownloadStream`이 끊긴 전송에서 false를 주는 동작(`retrydiag` `out3.txt`)을 놓치면 잘린 파일을 성공으로 돌려준다. `DownloadBytes`를 쓰지 않았는지 코드에서 본다.
  - 받는 스트림의 예외는 `FtpException`에 감싸여 온다(진단 S4). 예외 사슬을 보지 않으면 크기 초과가 일반 FTP 오류로 보고된다. 그래서 `R01-A19` 단위 시험에 가짜가 실제처럼 `FtpException`으로 감싸 던지는 행을 둔다(단계 9, `FtpDownloadTests#Download_OverLimitWithoutLocalPath_Fails`).
  - 시스템이 정리한 경로를 라이브러리가 바꾸지 않고 보내는지(`D01_09` 전제: `SanitizeTraversal=false`, 나머지 기본 설정)는 가짜로 판정할 수 없다. `R01-A60`·`R01-A62`의 실제 서버 행에서 드러난다.
- `D01_08`에서 사용자가 미확인인 채로 진행을 정한 전제(2026-12-09): 같은 이름 파일이 있을 때 서버가 `RNTO`를 받아 덮어쓰는지·거부하는지와 그 응답 코드, 서버의 파일 이름 길이 제한(임시 이름은 원래 이름보다 37자 길다), 서버가 `STOR` 실패 때 부분 파일을 남기는지. 짐작과 다르면 `R01-A25`·`R01-A41`의 실제 서버 행에서 이름 바꾸기 오류(`553` 등)나 임시 이름 올리기 실패로, 또는 실패 뒤 서버 목록에 `.tmp` 파일이 남는 것으로 드러난다. 이 밖에 `D01_08`의 "`File.Move`가 같은 볼륨에서 원자적인지"는 미확인이며, 실패로 드러나지 않는다(옮기는 도중 다른 프로세스가 반쯤 바뀐 파일을 볼 수 있음).
- `D01_05`·`D01_06`·`D01_09`의 실제 서버 미확인 전제(목록 형식·MLSD 지원, 한글 이름, 기본 폴더와 상대 경로 처리)는 `D01_07`대로 실제 서버 행에서 확인한다.
- `R01-A31` 시험은 같은 프로세스에서 다른 시험이 전역 인코딩 제공자를 등록하면 깨진다. 지금 저장소에는 `Encoding.RegisterProvider` 호출이 없다(검색). MSTest가 메서드 단위로 병렬 실행한다(`MSTestSettings.cs`).
- 닫힌 루프백 포트로 접속 실패를 만드는 시험은 이 PC에서 약 2초 걸렸다(진단 1회, OS 재시도에 따라 달라짐).
- 읽기 전용 속성으로 로컬 파일 지우기를 실패하게 만드는 시험(`R01-A47`, `R01-A48`)은 Windows 동작에 기댄다(진단 S7). 시험은 이 PC(Windows)에서 돌린다.

## 검증 방법

단위 테스트 명령(아래 "위와 같은 명령"): `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj --filter "FullyQualifiedName~Biz.Bizadm.MCP.ToolKit.Tests.Ftp"`. 가짜 세션의 인스턴스 이름은 `test`, 그 밖의 등록 인스턴스는 행에 적는다. `remotePath`는 스펙 수용 기준 절 머리의 전제대로 영문·숫자·한글·스페이스·`.`·`-`·`_`·`/`로 쓰고, `R01-A62` 행만 `\`를, `R01-A63` 행만 거부 문자를 더한다.

실제 서버 행의 전제(아래 "실제 서버 전제"): 이 태스크의 새 버전이 배포된 Bizadm MCP 서버에 `WithFtpTools`로 실제 FTP 서버 인스턴스(아래 `<실제>`, `NameEncoding` 없음)를 등록했고, 그 계정이 시험 폴더 `<시험 폴더>`(`/`로 시작하는 절대 경로)에 쓰기·이름 바꾸기·지우기 권한을 가지며, 그 서버의 접속·명령 기록을 볼 수 있다. 지금 환경에는 없다(위험 첫 줄). 실제 서버 행의 검증 경로는 실제 MCP 호출(`mcp__Bizadm_MCP__ftp_*`)이다. 기준에 단위 행과 실제 서버 행이 함께 있으면 둘 다 통과해야 통과다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R01-A1` | 단위 테스트 | `FtpRegistrationTests#WithFtpTools_RegistersFourToolsWithSchema` | 없음 | 위와 같은 명령(인스턴스 1개로 `AddMcpServer().WithFtpTools(...)` 등록 뒤 `GetServices<McpServerTool>()`) | `ftp_` 이름 Tool이 정확히 `ftp_download_file`, `ftp_list_directory`, `ftp_list_instances`, `ftp_upload_file`. 입력 스키마 `properties`: `ftp_list_directory`에 `instance`·`remotePath`, `ftp_download_file`에 `instance`·`remotePath`·`localPath`·`overwrite`, `ftp_upload_file`에 `instance`·`remotePath`·`content`·`contentBase64`·`localPath`·`overwrite`. 통과 |
| `R01-A2` | 단위 테스트 | `FtpRegistrationTests#WithFtpTools_InvalidInstance_ThrowsWithoutPassword`(`[DataRow]`), `#WithFtpTools_NoInstances_Throws` | 유효한 기준 인스턴스 `Name=a, Host=ftp.example.com, User=user-SECRET-7, Password=pw-SECRET-9`에서 한 값만 바꿈 | 위와 같은 명령. 행: `Name` null·`""`, 같은 이름 `a`와 `A` 두 개, `Host` null·`""`·`"ftp\u0001.x"`·`"ftp://x"`, `Port` 0·65536, `User` null·`""`·`"u\u0001"`, `Password` null·`""`·`"pw-SECRET-9\u0001"`, `NameEncoding` `(FtpNameEncoding)99`. 그리고 인스턴스 0개 | 모든 행이 `ArgumentException`으로 실패하고, 메시지에 `pw-SECRET-9`가 없다. 통과 |
| `R01-A3` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_PortOmitted_Uses21` | 없음 | 위와 같은 명령(`Port` 없는 인스턴스로 `FluentFtpSessionFactory.CreateClient`) | `client.Port`가 21. 통과 |
| `R01-A3` | 직접 호출(실제 MCP 호출) | `mcp__Bizadm_MCP__ftp_list_directory` | 실제 서버 전제, 21번 포트로 듣는 서버를 `Port` 없이 등록한 `<실제>` | `ftp_list_directory(instance=<실제>, remotePath=<시험 폴더>)` 뒤 서버 접속 기록을 본다 | 서버 기록에 이 호출의 접속이 21번 포트로 들어와 있다 |
| `R01-A9` | 단위 테스트 | `FtpCommonTests#EachCall_ConnectsAndDisposesOnce` | 없음 | 위와 같은 명령(`ftp_list_directory`를 두 번 부름) | 가짜 접속 수 2, 첫 세션은 둘째 접속 전에 해제됨, 둘째 세션도 끝나면 해제됨. 통과 |
| `R01-A9` | 직접 호출(실제 MCP 호출) | `mcp__Bizadm_MCP__ftp_list_directory` | 실제 서버 전제 | 같은 `instance=<실제>, remotePath=<시험 폴더>`로 두 번 부르고 서버 접속 기록을 본다 | 이 두 호출의 제어 연결이 2개이고, 첫 연결은 둘째 호출 전에 닫혀 있다 |
| `R01-A10` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_UsesPassiveOnly` | 없음 | 위와 같은 명령 | `client.Config.DataConnectionType`이 `FtpDataConnectionType.AutoPassive`. 통과 |
| `R01-A10` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제 | 1. `ftp_upload_file(instance=<실제>, remotePath=<시험 폴더>/a10.txt, content=a10)` 2. `ftp_list_directory(<시험 폴더>)` 3. `ftp_download_file(<시험 폴더>/a10.txt)` 4. 서버 명령 기록을 본다 | 세 호출의 데이터 연결 명령이 `EPSV`·`PASV`뿐이고 `PORT`·`EPRT`가 없다 |
| `R01-A11` | 단위 테스트 | `FtpDownloadTests#Download_KeepsBytes`, `FtpUploadTests#Upload_KeepsBytes` | 없음 | 위와 같은 명령. 원격 파일 바이트 `0D 0A 00 41 0A 0D FF`(가짜). 다운로드는 `localPath` 없이 한 번, `localPath`로 한 번. 업로드는 같은 바이트의 `contentBase64` | 다운로드 결과 `contentBase64`를 디코딩한 바이트와 `localPath` 파일 바이트가 원본과 같다. 업로드 뒤 가짜의 `remotePath` 바이트가 원본과 같다. 통과 |
| `R01-A11` | 직접 호출(실제 MCP 호출) | `ftp_upload_file`, `ftp_download_file` | 실제 서버 전제 | 1. `ftp_upload_file(remotePath=<시험 폴더>/a11.bin, contentBase64=DQoAQQoN/w==)` 2. `ftp_download_file(remotePath=<시험 폴더>/a11.bin)` | 2의 `contentBase64`가 `DQoAQQoN/w==`이고 서버 쪽 파일 크기가 7바이트 |
| `R01-A12` | 단위 테스트 | `FtpListInstancesTests#ListInstances_ReturnsFieldsWithoutCredentials` | 인스턴스 `prod`(`Host=ftp.example.com, Port=2121, NameEncoding=Cp949, Description=운영`), `dev`(`Host=10.0.0.5`, `Port`·`NameEncoding`·`Description` 없음), 둘 다 `User=user-SECRET-7, Password=pw-SECRET-9` | 위와 같은 명령 | 배열 2개(순서는 보지 않고 `name`으로 짝지음). `prod`: `{"name":"prod","description":"운영","host":"ftp.example.com","port":2121,"nameEncoding":"Cp949"}`, `dev`: `{"name":"dev","description":null,"host":"10.0.0.5","port":21,"nameEncoding":"Auto"}`(JSON 값 비교). 결과 문자열에 `user-SECRET-7`·`pw-SECRET-9`가 없다. 통과 |
| `R01-A13` | 단위 테스트 | `FtpCommonTests#MissingOrUnknownInstance_FailsWithNamesWithoutConnect`(`[DynamicData]`) | 인스턴스 `prod`, `dev` | 위와 같은 명령. 세 Tool 각각 `instance` null, `""`, `"   "`, `"nope"`(다른 입력은 유효: `remotePath=/a.txt`, 업로드는 `content=x`) | null·빈 문자열·스페이스만: 메시지가 `instance is required. Registered instances: `로 시작, `nope`: `Unknown FTP instance 'nope'. Registered instances: `로 시작. 두 경우 모두 그 뒤에 `prod`와 `dev`가 있다(순서는 보지 않음). 가짜 접속 수 0. 모든 행 통과 |
| `R01-A14` | 단위 테스트 | `FtpCommonTests#InputErrors_FailWithoutServerOrLocalAccess`(`[DynamicData]`) | 시험 폴더 `<tmp>`(비어 있음) | 위와 같은 명령. 행(Tool: 입력 → 메시지): 다운로드·업로드 `localPath=relative.txt`, `\\server\share\a.txt`, `\\?\C:\a.txt` → `localPath must be an absolute local file path; UNC and device paths are not allowed.` / 다운로드 `remotePath` null·`""`·`"  "`(`localPath=<tmp>\a.txt`) → `remotePath is required.` / 업로드 `remotePath` null·`""`(`content=x`) → `remotePath is required.` / 업로드 셋 다 없음, `content=x`+`localPath=<tmp>\a.txt` → `Provide exactly one of content, contentBase64, or localPath.` / 업로드 `content`=ASCII 5,242,881자 → `content exceeds 5242880 bytes.` / `contentBase64=QQ` → `contentBase64 is not valid base64.` / `contentBase64`=5,242,881바이트의 base64 → `contentBase64 exceeds 5242880 bytes.` | 각 행의 메시지가 같고, 가짜 접속 수 0, `<tmp>`에 파일이 하나도 생기지 않는다. 모든 행 통과 |
| `R01-A14` | 단위 테스트 | `FtpCommonTests#BlankPathInputs_SameAsOmitted`(`[DynamicData]`) | 가짜 기본 폴더 `/home/u`(항목 `x.txt`), 원격 `/a.txt`(`abc`), 폴더 `/d` | 위와 같은 명령. 행 쌍(빈 값 / 생략): 목록 `remotePath=""`·`"  "` / 생략, 다운로드 `remotePath=/a.txt, localPath=""`·`"  "` / 생략, 업로드 `remotePath=/d/u.txt, content=x, localPath=""` / `localPath` 생략 | 각 쌍의 결과 문자열이 같다(목록은 `/home/u` 항목, 다운로드는 `text`=`abc`이고 `savedPath` 없음, 업로드는 성공). 통과 |
| `R01-A15` | 단위 테스트 | `FtpListDirectoryTests#ListDirectory_MapsServerItemsInOrder`, `#ListDirectory_RemotePathOmitted_ListsWorkingDirectory` | 가짜 `ListAsync`가 `.`, `c.txt`(File, 3, `/d/c.txt`), `..`, `B`(Directory, -1, `/d/B`), `a.txt`(Link, 7, `/d/a.txt`) 순서로 줌. 기본 폴더 `/home/u` | 위와 같은 명령. 첫째 `remotePath=/d`, 둘째 `remotePath` 생략 | 첫째: 항목 3개, 순서 `c.txt`, `B`, `a.txt`, 각각 `path` `/d/c.txt`·`/d/B`·`/d/a.txt`, `type` `file`·`directory`·`link`, `size` 3·null·7, `.`·`..` 없음. 둘째: 가짜가 받은 목록 경로가 `/home/u`. 통과 |
| `R01-A15` | 직접 호출(실제 MCP 호출) | `ftp_list_directory` | 실제 서버 전제, `<시험 폴더>`에 파일 2개·폴더 1개 | `ftp_list_directory(remotePath=<시험 폴더>)`, `ftp_list_directory(remotePath 생략)`, 서버 명령 기록과 서버 쪽 실제 목록을 본다 | 결과 항목 수가 서버 목록(`.`·`..` 제외)과 같고 이름·종류·크기가 맞으며, 서버가 받은 `LIST`에 `-a`가 없다. 생략 호출의 항목이 로그인 기본 폴더의 항목이다 |
| `R01-A16` | 단위 테스트 | `FtpListDirectoryTests#ListDirectory_Modified` | 가짜 항목 `x`(`Modified=2026-01-01 10:30:00`, Kind `Unspecified`), `y`(`Modified=DateTime.MinValue`) | 위와 같은 명령 | `x.modified`=`2026-01-01T10:30:00`, `y.modified`=null. 통과 |
| `R01-A16` | 직접 호출(실제 MCP 호출) | `ftp_list_directory` | 실제 서버 전제 | `ftp_list_directory(remotePath=<시험 폴더>)`와 서버 쪽 목록 시각 | 각 `modified`가 서버가 준 날짜·시각과 같고 끝에 시간대 오프셋이 없다 |
| `R01-A17` | 단위 테스트 | `FtpListDirectoryTests#ListDirectory_MissingOrFilePath_FailsWithReply` | 가짜 `DirectoryExistsAsync`가 `/missing`·`/file.txt`에 false, `LastReply`=(`550`, `No such directory`) | 위와 같은 명령 | 두 경우 메시지 `FTP 'test' list /missing failed: 550 No such directory`, `FTP 'test' list /file.txt failed: 550 No such directory`, `ListAsync` 호출 0회. 통과 |
| `R01-A17` | 직접 호출(실제 MCP 호출) | `ftp_list_directory` | 실제 서버 전제, `<시험 폴더>/a10.txt` 있음 | `remotePath=<시험 폴더>/no-such-dir`, `remotePath=<시험 폴더>/a10.txt` | 둘 다 `FTP '<실제>' list <remotePath> failed: <응답 코드> <응답 문구>` 형식 오류 |
| `R01-A18` | 단위 테스트 | `FtpDownloadTests#Download_InlineTextOrBase64`(`[DataRow]`) | 가짜 원격 파일. `Cp949` 행은 가짜 `Encoding`이 CP949 | 위와 같은 명령. 행(이름: 바이트 → 필드): `a.txt`: `EF BB BF 41` → `text`, `b.txt`: `41 00 42` → `text`, `c.bin`: `EA B0 80`(가) → `text`, `d.txt`: `C3 28` → `contentBase64`, `e.txt`: `0x61` 5,242,880개 → `text`, `c.bin` + `NameEncoding=Cp949` → `text` | `text` 행: `new UTF8Encoding(false).GetBytes(text)`가 원본과 같고 `contentBase64` 키 없음. `contentBase64` 행: 디코딩 바이트가 원본과 같고 `text` 키 없음. 모든 행 통과 |
| `R01-A19` | 단위 테스트 | `FtpDownloadTests#Download_OverLimitWithoutLocalPath_Fails` | 가짜 원격 `/big.bin` 5,242,881바이트. 행 둘: 가짜가 넘는 쓰기 예외를 그대로 올림 / `FtpException`의 `InnerException`으로 감싸 올림 | 위와 같은 명령(`localPath` 없음) | 두 행 모두 `FTP 'test' download /big.bin failed: file is larger than 5242880 bytes. Provide localPath to save on the MCP server host.` 통과 |
| `R01-A20` | 단위 테스트 | `FtpDownloadTests#Download_ToLocalPath_SavesAndReturnsSavedPath` | `<tmp>` 폴더와 `<tmp>\x` 폴더. 원격 `/s.txt`(`hello`), `/big.bin`(6,291,456바이트) | 위와 같은 명령. `localPath=<tmp>\s.txt`, `localPath=<tmp>\x\..\t.txt`(원격 `/s.txt`), `localPath=<tmp>\big.bin` | 세 파일(`<tmp>\s.txt`, `<tmp>\t.txt`, `<tmp>\big.bin`) 바이트가 원격과 같다. `savedPath`가 각 `localPath`의 `Path.GetFullPath` 값과 같고(둘째는 `<tmp>\t.txt`) `~ftp-` 경로가 아니다. `/big.bin` 결과에 `text`·`contentBase64` 키가 없다. 통과 |
| `R01-A21` | 단위 테스트 | `FtpDownloadTests#Download_ExistingLocalFileWithoutOverwrite_FailsBeforeConnect`(`overwrite` 생략·false 두 행) | `<tmp>\a.txt`(내용 `old`, 수정 시각 2020-01-01 00:00:00으로 설정) | 위와 같은 명령(`remotePath=/a.txt`, `localPath=<tmp>\a.txt`) | 메시지 `localPath already exists. Set overwrite=true to replace it.`, 가짜 접속 수 0, 파일 내용 `old`, 수정 시각 2020-01-01 00:00:00. 두 행 통과 |
| `R01-A22` | 단위 테스트 | `FtpDownloadTests#Download_Overwrite_ReplacesLocalFile` | `<tmp>\a.txt`(`old`), 원격 `/a.txt`(`new-content`) | 위와 같은 명령(`overwrite=true`) | 파일 내용 `new-content`. 통과 |
| `R01-A23` | 단위 테스트 | `FtpUploadTests#Upload_EachSource_UploadsBytes` | 가짜 폴더 `/d`, `<tmp>\src.bin`(`01 02 03 04`) | 위와 같은 명령. `content=한글\r\n`, `contentBase64=AAEC`, `localPath=<tmp>\src.bin`을 각각 `/d/c1`, `/d/c2`, `/d/c3`로 | `/d/c1` = `ED 95 9C EA B8 80 0D 0A`(BOM 없음), `/d/c2` = `00 01 02`, `/d/c3` = `01 02 03 04`. 통과 |
| `R01-A24` | 단위 테스트 | `FtpUploadTests#Upload_ExistingWithoutOverwrite_Fails`(생략·false 두 행) | 가짜 `/d/a.txt`(`old`) | 위와 같은 명령(`content=new`) | 메시지 `FTP 'test' upload /d/a.txt failed: remote file already exists. Set overwrite=true to replace it.`, `/d/a.txt`=`old`, 업로드 호출 0회. 통과 |
| `R01-A25` | 단위 테스트 | `FtpUploadTests#Upload_ExistingWithOverwrite_ReplacesViaRename` | 가짜 `/d/a.txt`(`old`), 이름 바꾸기가 대상을 덮어씀 | 위와 같은 명령(`content=new, overwrite=true`) | `/d/a.txt`=`new`, 가짜가 받은 `/d/a.txt` 지우기 호출 0회. 통과 |
| `R01-A25` | 직접 호출(실제 MCP 호출) | `ftp_upload_file`, `ftp_download_file` | 실제 서버 전제, 같은 이름 파일 위로 이름 바꾸기를 받는 서버(없으면 미확인) | 1. `ftp_upload_file(remotePath=<시험 폴더>/a25.txt, content=old)` 2. 같은 경로에 `content=new, overwrite=true` 3. `ftp_download_file(<시험 폴더>/a25.txt)` | 2가 성공하고 3의 `text`가 `new` |
| `R01-A26` | 단위 테스트 | `FtpUploadTests#Upload_MissingParent_Fails` | 가짜에 `/nodir` 없음 | 위와 같은 명령(`remotePath=/nodir/a.txt, content=x`) | 메시지 `FTP 'test' upload /nodir/a.txt failed: remote directory does not exist.`(뒤에 `could not be deleted` 문구 없음), 가짜의 파일·폴더 변화 없음, 업로드 호출 0회. 통과 |
| `R01-A27` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_NameEncoding_SetsClientEncoding`(`[DataRow]`) | 없음 | 위와 같은 명령. `Cp949`, `Utf8` | `client.Encoding.CodePage`가 949, 65001. 통과 |
| `R01-A27` | 직접 호출(실제 MCP 호출) | `ftp_upload_file`, `ftp_list_directory` | 실제 서버 전제, FEAT에 UTF8을 알리는 서버를 `NameEncoding=Cp949`로 등록한 `<실제-cp949>`와 FEAT에 UTF8이 없는 서버를 `NameEncoding=Utf8`로 등록한 `<실제-utf8>`(UTF8이 없는 서버가 없으면 4는 미확인) | 1. `<실제-cp949>`로 `remotePath=<시험 폴더>/한글.txt, content=a` 2. 서버 명령 기록에서 경로 바이트 3. 서버에 CP949 이름 `가나.txt`를 둔 폴더를 `ftp_list_directory` 4. `<실제-utf8>`로 1·2 | 2의 `한글` 바이트가 `C7 D1 B1 DB`, 3의 결과에 `가나.txt`, 4의 바이트가 `ED 95 9C EA B8 80` |
| `R01-A28` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_NameEncoding_SetsClientEncoding`의 지정 없음 행, `FtpCommonTests#UnencodableRemotePath_FailsBeforePathCommand`의 행 | 없음 | 위와 같은 명령(그 시험의 업로드는 `content=x`) | 지정 없음: `client.Encoding.CodePage`가 20127(라이브러리 기본, 접속 때 FEAT로 바뀜). ASCII 세션에 `/a.txt`는 통과하고 `/폴더/a.txt`는 `remotePath cannot be encoded in ASCII.` 통과 |
| `R01-A28` | 직접 호출(실제 MCP 호출) | `ftp_upload_file` | 실제 서버 전제, `NameEncoding` 없이 등록한 FEAT에 UTF8을 알리는 서버 `<실제>`와 FEAT에 UTF8이 없는 서버 `<실제-ascii>`(없으면 3은 미확인) | 1. `<실제>`에 `remotePath=<시험 폴더>/한글.txt, content=x` 2. 경로 바이트 확인 3. `<실제-ascii>`에 `<시험 폴더>/ascii.txt`와 `<시험 폴더>/한글.txt`(둘 다 `content=x`) | 2가 `ED 95 9C EA B8 80`. 3에서 `ascii.txt`는 성공, `한글.txt`는 `remotePath cannot be encoded in ASCII.` |
| `R01-A29` | 단위 테스트 | `FtpCommonTests#UnencodableRemotePath_FailsBeforePathCommand`(`[DynamicData]`) | 가짜 `Encoding`이 ASCII, 기본 폴더 `/home/u` | 위와 같은 명령. 세 Tool 각각 `/폴더/a.txt`, 상대 경로 `폴더/a.txt`(업로드는 `content=x`) | 메시지 `remotePath cannot be encoded in ASCII.`(메시지에 `remotePath` 있음), 가짜의 경로를 담은 호출 0회. 모든 행 통과 |
| `R01-A29` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제, `NameEncoding` 없이 등록한 FEAT에 UTF8이 없는 서버 `<실제-ascii>`(없으면 미확인) | 세 Tool을 `remotePath=<시험 폴더>/한글.txt`로(업로드는 `content=x`) 부르고 서버 명령 기록을 본다 | 세 호출 모두 오류 `remotePath cannot be encoded in ASCII.`, 서버 기록에 그 경로를 담은 명령 없음 |
| `R01-A30` | 직접 호출(실제 MCP 호출) | `ftp_list_directory` | 실제 서버 전제, 그 접속의 인코딩으로 디코딩할 수 없는 바이트(예: UTF-8 접속에서 `C7 41 2E 74 78 74`)의 이름을 가진 파일이 있는 서버(없으면 미확인) | 그 폴더를 `ftp_list_directory`로 보고, 같은 이름 바이트를 `new UTF8Encoding(false).GetString`(CP949 접속이면 `CodePagesEncodingProvider.Instance.GetEncoding(949).GetString`)으로 디코딩한 문자열과 견준다 | 그 항목의 `name`이 디코딩한 문자열과 같다(UTF-8이면 `\uFFFDA.txt`) |
| `R01-A31` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_Cp949_DoesNotRegisterGlobalProvider`, `FtpCommonTests#Cp949Call_ThenGlobalEncodingStillFails` | 둘째: 실제 `FluentFtpSessionFactory`, `Host=127.0.0.1`, `Port`=리스너로 받아 곧바로 닫은 포트, `NameEncoding=Cp949` | 위와 같은 명령. 첫째는 `CreateClient` 뒤, 둘째는 `ftp_list_directory(remotePath=/)`(접속 실패) 뒤 `Encoding.GetEncoding(949)` | 둘 다 `NotSupportedException`. 둘째 Tool 호출은 `FTP 'test' list / failed: ` 로 시작하는 오류. 통과 |
| `R01-A32` | 단위 테스트 | `FtpCommonTests#ServerReplyAndTransportFailures_UseCommonFormat`(`[DynamicData]`) | 가짜 | 위와 같은 명령. 행: 이름 바꾸기가 `FtpReplyException("553","file exists")`(업로드 `/d/a.txt`, `content=x`, `overwrite=true`) / 올리기가 `FtpReplyException("451","local error")`(같은 업로드 입력) / 접속이 `TimeoutException("Timed out trying to connect!")`(목록 `/d`) / 접속이 `SocketException`(목록 `/d`) | 메시지가 차례로 `FTP 'test' upload /d/a.txt failed: 553 file exists`로 시작, `FTP 'test' upload /d/a.txt failed: 451 local error`로 시작, `FTP 'test' list /d failed: Timed out trying to connect!`, `FTP 'test' list /d failed: <그 SocketException의 Message>`. 모든 행 통과 |
| `R01-A32` | 직접 호출(실제 MCP 호출) | `ftp_download_file`, `ftp_list_directory` | 실제 서버 전제 | 1. `ftp_download_file(remotePath=<시험 폴더>/no-such.txt)` 2. 듣지 않는 포트로 등록한 `<실제-닫힘>`으로 `ftp_list_directory` | 1: `FTP '<실제>' download <시험 폴더>/no-such.txt failed: 550 ...`처럼 응답 코드와 문구. 2: `... failed: ` 뒤에 예외 메시지 |
| `R01-A33` | 단위 테스트 | `FtpCommonTests#Failures_NeverContainPassword`, `FtpRegistrationTests#WithFtpTools_InvalidInstance_ThrowsWithoutPassword` | 비밀번호 `pw-SECRET-9` | 위와 같은 명령. 접속이 `FtpReplyException("530","Login incorrect.")`, `TimeoutException`, 실제 팩터리의 닫힌 포트 접속, 그리고 네 Tool 성공 결과(가짜, 업로드는 `content=x`) | 모든 오류 메시지와 네 결과 문자열에 `pw-SECRET-9`가 없다. 등록 오류 행도 같다(`R01-A2`). 통과 |
| `R01-A35` | 단위 테스트 | `FtpRegistrationTests#WithFtpTools_ToolAnnotationsMatchSpec` | 없음 | 위와 같은 명령 | (`ReadOnlyHint`, `IdempotentHint`, `DestructiveHint`, `OpenWorldHint`): `ftp_list_instances` (true, true, false, false), `ftp_list_directory` (true, true, false, true), `ftp_download_file` (false, true, true, true), `ftp_upload_file` (false, false, true, true). 통과 |
| `R01-A36` | 실행 | `ReadMe.md` | 단계 10 완료 | 1. `grep -n -e "FTP Tool 등록" -e "WithFtpTools" ReadMe.md` 2. 1에서 찾은 `### FTP Tool 등록` 줄부터 다음 `###` 줄까지 읽는다 3. `grep -n "암복호" ReadMe.md` 4. `grep -n -e "ftp_list_instances" -e "ftp_list_directory" -e "ftp_download_file" -e "ftp_upload_file" ReadMe.md` 5. `grep -n "Tools.Ftp.FtpTools" ReadMe.md` | 1: `### FTP Tool 등록` 줄과 등록 예시의 `WithFtpTools` 줄. 2: 그 절의 옵션 표에 `Name`, `Host`, `Port`, `User`, `Password`, `NameEncoding`, `Description`이 각 한 줄이고 설명 칸이 채워짐. 3: FTP 절의 암복호 소비 서버 책임 문장. 4: FTP 절 표에 네 Tool 각 한 줄이고 파라미터·힌트·반환이 `C01-I2`~`C01-I5`와 같음. 5: 제공 Tool 표 줄(`4`)과 절 제목 줄 |
| `R01-A37` | 단위 테스트 | `FtpListDirectoryTests#ListDirectory_Size` | 가짜 항목 `s`(`Size=5`), `n`(`Size=-1`) | 위와 같은 명령 | `s.size`=5, `n.size`=null. 통과 |
| `R01-A38` | 단위 테스트 | `FtpUploadTests#Upload_EmptyLocalFile_UploadsZeroBytes` | `<tmp>\empty.bin`(0바이트), 가짜 `/d` | 위와 같은 명령(`localPath=<tmp>\empty.bin, remotePath=/d/e.bin`) | 성공, 가짜 `/d/e.bin` 0바이트, 결과 `size`=0. 통과 |
| `R01-A39` | 단위 테스트 | `FtpDownloadTests#Download_MissingParent_FailsBeforeConnect` | `<tmp>`에 `nodir` 없음 | 위와 같은 명령(`localPath=<tmp>\nodir\a.txt`) | 메시지가 `localPath could not be written: `로 시작, 가짜 접속 수 0, `<tmp>\nodir`가 없다. 통과 |
| `R01-A40` | 단위 테스트 | `FtpCommonTests#RelativeRemotePath_ResolvedAgainstWorkingDirectory`(`[DynamicData]`) | 가짜 기본 폴더 `/home/u`, 폴더 `/home/u/sub`, 파일 `/home/u/sub/a.txt`, 목록 항목 `FullName=/home/u/sub/a.txt`. 둘째 행은 기본 폴더 `/` | 위와 같은 명령. `ftp_list_directory(sub)`, `ftp_download_file(sub/a.txt)`, `ftp_upload_file(sub/b.txt, content=x)`. 둘째 행: 기본 폴더 `/`에서 `ftp_download_file(a.txt)` | 가짜가 받은 경로가 각각 `/home/u/sub`, `/home/u/sub/a.txt`, 임시 `/home/u/sub/b.txt.<32자>.tmp`와 이름 바꾸기 대상 `/home/u/sub/b.txt`. 목록 결과 `path`=`/home/u/sub/a.txt`. 둘째 행: `/a.txt`. 통과 |
| `R01-A40` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제, 로그인 기본 폴더 아래 `<상대 폴더>` | 1. `ftp_upload_file(<상대 폴더>/a40.txt, content=x)` 2. `ftp_download_file(<상대 폴더>/a40.txt)` 3. `ftp_list_directory(<상대 폴더>)`(셋 다 `/`로 시작하지 않는 경로) 4. 서버 명령 기록을 본다 | 대상이 기본 폴더 아래 경로이고, 목록 결과 `path`가 모두 `/`로 시작한다 |
| `R01-A41` | 단위 테스트 | `FtpUploadTests#Upload_UsesTempNameInSameFolder` | 가짜 `/d`. 행: 원격 파일 없음 + `overwrite` false / 없음 + true / `/d/a.txt` 있음 + true | 위와 같은 명령(`remotePath=/d/a.txt, content=x`, 같은 경로로 두 번) | 업로드 임시 이름이 `^/d/a\.txt\.[0-9a-f]{32}\.tmp$`에 맞고, 두 번의 임시 이름이 다르며, 끝난 뒤 가짜에 `.tmp` 파일이 없고 `/d/a.txt`=`x`. 모든 행 통과 |
| `R01-A41` | 직접 호출(실제 MCP 호출) | `ftp_upload_file`, `ftp_list_directory` | 실제 서버 전제(있는 파일 행은 같은 이름 위로 이름 바꾸기를 받는 서버, 없으면 그 행 미확인) | 1. `ftp_upload_file(<시험 폴더>/a41.txt, content=x, overwrite=true)`를 두 번 부른다 2. 서버 명령 기록에서 `STOR`·`RNFR`·`RNTO` 경로 3. `ftp_list_directory(<시험 폴더>)` | 2의 `STOR` 경로가 `<시험 폴더>/a41.txt.<32자 16진수>.tmp`이고 두 번이 다르며, 3에 `.tmp` 항목이 없다 |
| `R01-A43` | 단위 테스트 | `FtpUploadTests#Upload_UploadOrRenameFailure_KeepsRemoteFile`(두 행) | 가짜 `/d/a.txt`(`old`). 행1: 올리기가 임시 파일에 `ne`를 남긴 뒤 `FtpReplyException("451","disk full")`, 행2: 이름 바꾸기가 `FtpReplyException("553","file exists")` | 위와 같은 명령(`content=new, overwrite=true`) | 두 행 모두 오류, `/d/a.txt`=`old`. 통과 |
| `R01-A44` | 단위 테스트 | `FtpUploadTests#Upload_Failure_DeletesTempOrAppendsDeleteError`(네 행) | `R01-A43`의 두 행 × 지우기 성공 / 지우기가 `FtpReplyException("550","permission denied")` | 위와 같은 명령, `newGuid` 고정(`00000000000000000000000000000001`) | 지우기 성공 행: 가짜에 `.tmp` 없음. 지우기 실패 행: 메시지가 `R01-A43` 그 행의 메시지로 시작하고 `; temporary file /d/a.txt.00000000000000000000000000000001.tmp could not be deleted: 550 permission denied`로 끝난다. 모든 행 통과 |
| `R01-A45` | 단위 테스트 | `FtpDownloadTests#Download_TempFileNamingAndCleanup` | `<tmp>`, 원격 `/a.txt`(`abc`), 가짜의 다운로드 중 콜백이 `<tmp>`의 파일 이름 목록을 기록 | 위와 같은 명령(`localPath=<tmp>\a.txt`, 두 번째는 `overwrite=true`) | 각 호출에서 콜백이 기록한 목록에 `~ftp-[0-9a-f]{32}.tmp`에 맞는 이름이 하나 있고 두 번의 이름이 다르며, 끝난 뒤 `<tmp>`에 `~ftp-*.tmp`가 없고 `<tmp>\a.txt`=`abc`. 통과 |
| `R01-A47` | 단위 테스트 | `FtpDownloadTests#Download_Failure_KeepsLocalFile`(세 행) | 행1: `<tmp>\a.txt`(`old`), `overwrite=true`, 가짜가 4바이트를 쓴 뒤 `FtpReplyException("426","transfer aborted")`. 행2: `<tmp>\a.txt`(`old`, 읽기 전용), `overwrite=true`, 받기 성공. 행3: `<tmp>\a.txt` 없음, 행1의 받기 실패 | 위와 같은 명령 | 행1: `FTP 'test' download /a.txt failed: 426 transfer aborted`, 내용 `old`. 행2: 메시지가 `localPath could not be written: `로 시작, 내용 `old`. 행3: 오류, `<tmp>\a.txt` 없음. 통과 |
| `R01-A48` | 단위 테스트 | `FtpDownloadTests#Download_Failure_DeletesTempOrAppendsDeleteError` | `R01-A47`의 행 / 행1에서 가짜가 실패 전에 임시 파일을 읽기 전용으로 바꿈(진단 S7) | 위와 같은 명령, `newGuid` 고정(`...01`) | `R01-A47` 행들: `<tmp>`에 `~ftp-*.tmp` 없음. 읽기 전용 행: 메시지가 `FTP 'test' download /a.txt failed: 426 transfer aborted; temporary file <tmp>\~ftp-00000000000000000000000000000001.tmp could not be deleted: `로 시작. 통과 |
| `R01-A49` | 단위 테스트 | `FtpDownloadTests#Download_FileAppearsDuringTransfer_FailsWithoutChangingIt` | `<tmp>\a.txt` 없음, 가짜가 받는 동안 `<tmp>\a.txt`(`intruder`)를 만듦 | 위와 같은 명령(`overwrite` 생략) | 메시지 `localPath already exists. Set overwrite=true to replace it.`, 파일 `intruder`, `~ftp-*.tmp` 없음. 통과 |
| `R01-A50` | 단위 테스트 | `FtpUploadTests#Upload_EmptyContent_UploadsZeroBytes`(두 행) | 가짜 `/d` | 위와 같은 명령. `content=""`, `contentBase64=""` | 두 행 모두 성공, 가짜 파일 0바이트, `Provide exactly one ...` 오류 없음. 통과 |
| `R01-A51` | 단위 테스트 | `FtpUploadTests#Upload_ReturnsFullPathAndSize`(여섯 행) | 가짜 기본 폴더 `/home/u`, 폴더 `/d`·`/home/u/sub`·`/home/u/sub/..`, `<tmp>\four.bin`(4바이트) | 위와 같은 명령. `/d/a.txt`+`content=abc` / `/d/b.txt`+`contentBase64=AAEC` / `/d/c.bin`+`localPath=<tmp>\four.bin` / `/d/e.txt`+`content=""` / `sub/r.txt`+`content=가` / `sub/../s.txt`+`content=x` | 결과 차례로 `{"remotePath":"/d/a.txt","size":3}`, `{"remotePath":"/d/b.txt","size":3}`, `{"remotePath":"/d/c.bin","size":4}`, `{"remotePath":"/d/e.txt","size":0}`, `{"remotePath":"/home/u/sub/r.txt","size":3}`, `{"remotePath":"/home/u/sub/../s.txt","size":1}`. 통과 |
| `R01-A52` | 단위 테스트 | `FtpDownloadTests#Download_LocalPathIsDirectory_FailsBeforeConnect`(`overwrite` 생략·true) | `<tmp>\dir` 폴더 | 위와 같은 명령(`localPath=<tmp>\dir`) | 메시지 `localPath is a directory.`, 가짜 접속 수 0. 두 행 통과 |
| `R01-A54` | 단위 테스트 | `FtpUploadTests#Upload_MissingLocalFile_FailsBeforeConnect` | `<tmp>\none.bin` 없음 | 위와 같은 명령(`localPath=<tmp>\none.bin, remotePath=/d/a.bin`) | 메시지 `localPath was not found: <tmp>\none.bin`, 가짜 접속 수 0. 통과 |
| `R01-A58` | 단위 테스트 | `FtpCommonTests#InstanceCaseDiffers_ErrorUsesRegisteredName`(`[DynamicData]`) | 인스턴스 `Prod`, 가짜 `DirectoryExistsAsync`가 `/missing`에 false(`LastReply`=(`550`, `No such directory`)), 원격 `/missing` 없음, 폴더 `/missing`(업로드 상위)도 없음 | 위와 같은 명령. `instance=prod`로 `ftp_list_directory(/missing)`, `ftp_download_file(/missing/a.txt)`(가짜가 `FtpReplyException("550","not found")`), `ftp_upload_file(/missing/a.txt, content=x)` | 세 메시지가 `FTP 'Prod' `로 시작한다. 통과 |
| `R01-A60` | 단위 테스트 | `FtpClientFactoryTests#CreateClient_SanitizeSettings`, `FtpCommonTests#DotSegments_SentUnresolved`(`[DynamicData]`) | 둘째: 가짜 기본 폴더 `/home/u`, 폴더·파일을 받은 경로 문자열 그대로 둠(`/home/u/..`, `/home/u/sub/../x`, `/home/u/../a.txt`, `/home/u/a..b.txt`, 폴더 `/home/u`·`/home/u/..`) | 위와 같은 명령. 첫째: `CreateClient` 뒤 `client.Config` 값. 둘째: 목록 `/home/u/..`·`sub/../x`, 다운로드 `../a.txt`, 업로드 `/home/u/a..b.txt`·`../up.txt`(`content=x`) | 첫째: `SanitizeTraversal`=false이고 `SanitizeMode`·`SanitizeUrlEncoding`·`SanitizeControlChars`·`SanitizeUnicodeSpoofing`·`SanitizeMultiline`이 `new FtpConfig()`와 같다. 둘째: 가짜가 받은 경로가 차례로 `/home/u/..`, `/home/u/sub/../x`, `/home/u/../a.txt`, 이름 바꾸기 대상 `/home/u/a..b.txt`, `/home/u/../up.txt`. 통과 |
| `R01-A60` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제, `<시험 폴더>/sub` 폴더와 `<시험 폴더>/a10.txt` 있음 | 1. `ftp_list_directory(<시험 폴더>/sub/..)` 2. `ftp_download_file(<시험 폴더>/sub/../a10.txt)` 3. `ftp_upload_file(<시험 폴더>/a..b.txt, content=x)` 4. 서버 명령 기록을 본다 | 4에서 `LIST`·`RETR`·`RNTO`의 경로가 차례로 `<시험 폴더>/sub/..`, `<시험 폴더>/sub/../a10.txt`, `<시험 폴더>/a..b.txt`이다 |
| `R01-A62` | 단위 테스트 | `FtpCommonTests#RemotePath_IsCleanedBeforeSending`(`[DynamicData]`) | 가짜 기본 폴더 `/home/u`, 폴더 `/d`·`/home/u/sub`, 파일 `/d/a.txt` | 위와 같은 명령. 목록 `" /d/ "`·`"sub//"`, 다운로드 `"\d\a.txt"`·`"/d//a.txt "`, 업로드 `" sub\b.txt"`(`content=x`) | 가짜가 받은 경로가 차례로 `/d`, `/home/u/sub`, `/d/a.txt`, `/d/a.txt`, 이름 바꾸기 대상 `/home/u/sub/b.txt`. 통과 |
| `R01-A62` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제, `<시험 폴더>/a10.txt` 있음 | 1. `ftp_list_directory("<시험 폴더>/ ")` 2. `ftp_download_file` 에 `<시험 폴더>`의 `/`를 `\`로 바꾸고 `\\a10.txt`를 붙인 값 3. `ftp_upload_file(" <시험 폴더>//a62.txt", content=x)` 4. 서버 명령 기록을 본다 | 4에서 `LIST`·`RETR`·`RNTO`의 경로가 차례로 `<시험 폴더>`, `<시험 폴더>/a10.txt`, `<시험 폴더>/a62.txt`이다 |
| `R01-A63` | 단위 테스트 | `FtpCommonTests#RejectedCharacter_FailsWithoutPathCommand`(`[DynamicData]`) | 가짜 폴더 `/d`, 파일 `/d/a;b.txt`, `<tmp>` | 위와 같은 명령. 목록 `/d/100%`, 다운로드 `/d/a;b.txt`(`localPath` 없음, 그리고 `localPath=<tmp>\a.txt`), 업로드 `/d/50%.txt`(`content=x`, `overwrite=true`) | 메시지가 차례로 `FTP 'test' list /d/100% failed: `, `FTP 'test' download /d/a;b.txt failed: `, 같은 다운로드 문구, `FTP 'test' upload /d/50%.txt failed: `로 시작하고, 가짜의 경로를 담은 호출 0회, `<tmp>`에 파일 없음. 통과 |
| `R01-A63` | 직접 호출(실제 MCP 호출) | `ftp_list_directory`, `ftp_download_file`, `ftp_upload_file` | 실제 서버 전제 | 1. `ftp_list_directory(<시험 폴더>/d%zz)` 2. `ftp_download_file(<시험 폴더>/a;b.txt)` 3. `ftp_upload_file(<시험 폴더>/50%.txt, content=x)` 4. 서버 명령 기록을 본다 | 1~3이 `FTP '<실제>' <동작> <remotePath> failed: ` 형식 오류이고, 4에 그 경로를 담은 명령이 없다 |

## 원칙 점검

- 적용 규칙
  - `workflow/spec-driven.md`·`-documents.md`: 승인된 48개 요구사항만 구현, 스펙이 정하지 않은 동작은 구현으로 정하지 않고 시험하지 않음, 4절 검증과 문서 맞춤, 커밋은 사용자 승인 뒤
  - `workflow/code-naming.md`: 식별자는 영어(`FtpTools`, `IFtpSession`, `Download_KeepsBytes` 등). 결정·요구를 대신하는 주석을 쓰지 않는다
  - `workflow/ownership-design.md`: 세션은 `IAsyncDisposable`로 `await using` 범위에서 해제, 등록한 인스턴스는 받은 값으로 새로 만들어 바꾸지 않음(`C01-E1` 불변), 공유 가변 상태 없음(가짜의 기록은 시험 하나에서만 씀), 다운로드 버퍼는 상한까지만 모음
  - `workflow/repository-content.md`: README·시험에 실제 계정·비밀번호를 넣지 않음(자리 표시와 시험 값만), 문서에 저장소 기준 상대 경로만
  - `dotnet/nuget-package-selection.md`: FluentFTP 55.1.0(net10.0 호환, 55.1 줄 최신 패치, 취약점·deprecated 없음)
  - `dotnet/project-creation.md`: 기존 MSTest 시험 프로젝트에 더함, 새 프로젝트 없음
  - `git/github-issue.md`·`git/commit-message.md`: 커밋 제목 `feat: [ftp/T01_01] #7 ...`, 이슈 #7은 반영 뒤 종결
  - 전역 `mcp-verification.md`: 실제 서버 행은 실제 `mcp__Bizadm_MCP__ftp_*` 호출로만 판정
- 충돌: 없음. `dotnet/kms-config-secrets.md`는 비밀번호 암복호를 소비 서버 책임으로 둔 스펙 "범위 밖"이라 이 태스크에서 적용하지 않는다. `dotnet/nuget-pack.md`는 패키징을 하지 않아 해당 없다.
