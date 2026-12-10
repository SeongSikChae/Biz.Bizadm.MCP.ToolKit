---
출처: R01-R1, R01-R2, R01-R3, R01-R4, R01-R5, R01-R6, R01-R7, R01-R8, R01-R9, R01-R10, R01-R11, R01-R12, R01-R13, R01-R14, R01-R15, R01-R16, D01_01, D01_02, D01_03, D01_04, D01_05
상태: 끝남
태스크 검토: 끝남(2회차, 2026-12-10)
---

# T01_01 코드 구조 개요 Tool 구현

## 읽을 것

- 요구사항: `R01-R1`~`R01-R16`
- 수용 기준: `R01-A1`~`R01-A25`
- 결정: `D01_01`~`D01_05`
- 계약: `C01-E1`~`C01-E3`, `C01-I1`~`C01-I4`, `C01` "공통"(용어·입출력 모양·오류 표)
- 스펙 `R01`의 "전제"와 "범위 밖"(결과를 정하지 않는 입력)
- 따라 만들 기존 코드: `src/Biz.Bizadm.MCP.ToolKit/FtpMcpServerBuilderExtensions.cs`(등록·검증·복사본), `src/Biz.Bizadm.MCP.ToolKit/Tools/Ftp/FtpTools.cs`(Tool 힌트·설명·JSON 응답), `src/Biz.Bizadm.MCP.ToolKit/AgentResource/AgentResourcePath.cs`(경로 해석), `src/Biz.Bizadm.MCP.ToolKit/Relay/McpRelayValidation.cs`(목록·null 항목 검사), `tests/Biz.Bizadm.MCP.ToolKit.Tests/Ftp/FtpRegistrationTests.cs`(등록·힌트·스키마 시험 모양)

## 고칠 파일

새 파일(이름은 제안이며, 폴더·네임스페이스 규칙은 `Ftp`와 같다):

- `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysis/CodeAnalysisOptions.cs`: `C01-E1` 옵션(`Roots`)
- `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysis/CodeRoot.cs`: `C01-E1` 루트(`Name`, `Path`, `Description`)
- `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysis/CodeDeclaration.cs`: 선언 항목(`C01-E2`)을 담는 내부 불변 값
- `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysis/CSharpSyntaxReader.cs`: 내부. 글 한 편을 구문 분석해 줄 수·구문 오류 수·선언 항목 트리·꺼진 구간을 돌려준다
- `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysisMcpServerBuilderExtensions.cs`: `C01-I1` `WithCodeAnalysisTools`
- `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeAnalysis/CodeAnalysisTools.cs`: `C01-I2`~`C01-I4` Tool 세 개
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeAnalysis/` 아래 시험 파일: `CodeAnalysisTestSupport.cs`(임시 루트·JSON 도우미), `CodeAnalysisRegistrationTests.cs`, `CodeListRootsTests.cs`, `CodeOutlineTests.cs`, `CodeFindDeclarationsTests.cs`, `CodeAnalysisErrorTests.cs`, `CodeAnalysisRepositoryTests.cs`
- `docs/feature/code-analysis/R01_코드_구조_개요/V01_01_코드_구조_개요_Tool_구현.html`: 검증 보고서

고치는 기존 파일:

- `Directory.Packages.props`: `Microsoft.CodeAnalysis.CSharp` 5.12.0 `PackageVersion` 추가
- `src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj`: 버전 없는 `PackageReference` 추가
- `docs/feature/code-analysis/R01_코드_구조_개요/R01_코드_구조_개요.md`, `C01_계약.md`, `D01_01`~`D01_05`: 검증 뒤 상태·"최신 검증"·"지금 동작"·"파일"·"코드" 칸·번호 대장(spec-driven 4절 문서 맞춤)

고치지 않는 것: `ReadMe.md`, 패키지 `Version`·`PackageTags`·`Description`, 다른 Tool. 이 스펙의 진행 범위에 없다.

기존 `AgentResourcePath`와 `McpRelayValidation`은 그대로 부른다. 둘 다 같은 어셈블리의 `internal` 형식이다. 시험은 `InternalsVisibleTo`로 내부 형식을 볼 수 있다.

## 할 일

### 단계 1: 패키지 참조

- `Directory.Packages.props`에 `Microsoft.CodeAnalysis.CSharp` 5.12.0을, 라이브러리 csproj에 버전 없는 `PackageReference`를 더한다. 시험 프로젝트는 라이브러리를 `ProjectReference`로 참조하므로 Roslyn 형식이 시험에서도 보인다(2026-12-10 복사본에서 확인).

확인: 절차 B(빌드 경고 0·오류 0)와 절차 P(취약·deprecated 없음)

### 단계 2: 옵션·루트·등록 (`C01-E1`, `C01-I1`, `R01-R1`, `R01-R2`)

- `CodeRoot`는 `Name`, `Path`(string, 기본 빈 문자열), `Description`(string?)을 가진 `sealed class`, `CodeAnalysisOptions`는 `IList<CodeRoot> Roots`(기본 빈 목록)를 가진 `sealed class`다. `FtpInstance`·`FtpOptions`와 같은 모양이다. 공개 멤버에는 XML 문서 주석을 단다(없으면 `CS1591` 경고가 나고 빌드 경고 0이 깨진다. 복사본에서 확인).
- `WithCodeAnalysisTools`는 `WithFtpTools`와 같은 순서로 쓴다: 인자 null 검사 → 옵션을 만들어 `configure` 호출 → 검사하며 복사본 만들기 → `AddSingleton(복사본)` → `WithTools<CodeAnalysisTools>()` → 같은 `builder` 반환.
- 검사 항목과 예외 종류는 `C01-I1` 오류 표 그대로다. 목록이 null·0개는 `McpRelayValidation.RequireInstances`, null 항목은 `McpRelayValidation.NotNull`을 쓴다. 이름 중복은 `StringComparer.OrdinalIgnoreCase`의 `HashSet`, `Path`는 `Path.IsPathFullyQualified`로 본다. 복사본의 `Path`는 `Path.GetFullPath` 결과이고, `Roots`는 `AsReadOnly()`로 내보낸다.
- 이름 앞뒤 공백 자르기와 제어 문자 거부는 하지 않는다(`D01_02`).

확인: 단계 8의 등록 시험(`R01-A1`, `R01-A2`)이 통과

### 단계 3: 경로 해석·파일 읽기·구문 분석 (`C01` 공통, `C01-E2`, `R01-R4`~`R01-R7`, `R01-R10`, `R01-R11`, `R01-R15`)

- `CodeAnalysisTools`는 `CodeAnalysisOptions`를 생성자로 받는다(`RuleDocumentTools`와 같은 방식이라 DI가 만든다). 생성자에서 루트 이름 → `CodeRoot` 사전(대소문자 무시)을 만든다. 루트 이름으로 찾지 못하거나 `root`가 null·빈 문자열이면 `C01` 오류 표의 두 행대로 등록된 루트 이름 전부를 메시지에 넣는다.
- 경로 해석: `AgentResourcePath.Normalize` → `AgentResourcePath.Resolve(루트 경로, 정리한 경로, "code root")`. `Resolve`의 메시지에는 받은 경로가 없으므로(`R01-A23`이 받은 경로를 요구) `McpException`을 잡아 받은 `path` 원문을 넣은 새 `McpException`으로 다시 던진다. 응답의 `path`는 해석한 절대 경로에서 `Path.GetRelativePath(루트, 절대 경로)`로 얻고 `\`를 `/`로 바꾼다.
- 대상 파일은 확장자가 `.cs`(대소문자 무시)인 파일이다. 파일 크기는 `FileInfo.Length`로 보고, 상한은 5,242,880바이트(`C01` 공통)다. 응답 글자 수 상한 50,000, `limit` 기본 25·범위 1~100은 `CodeAnalysisTools` 안의 상수 한 곳에 둔다.
- `CSharpSyntaxReader`: `File.ReadAllText`로 읽은 글을 `CSharpSyntaxTree.ParseText(글, CSharpParseOptions.Default)`로 한 번 분석한다. 돌려줄 것은 줄 수(`tree.GetText().Lines.Count`), 구문 오류 수(`tree.GetDiagnostics()` 가운데 `Severity`가 `Error`), 선언 항목 트리, 꺼진 구간 목록이다.
- 선언 항목 트리: 노드의 자식 중 `MemberDeclarationSyntax`이면서 `GlobalStatementSyntax`·`IncompleteMemberSyntax`가 아닌 것을 소스 순서대로 재귀해 만든다(`C01` 공통 "선언 노드"). 지역 함수·람다는 `MemberDeclarationSyntax`가 아니라 내지 않는다.
- `kind`는 `node.Kind().ToString()`, `line`·`endLine`은 `C01-E2` 표의 식 그대로 쓴다.
- `name`은 `C01-E2` 표의 규칙대로 낸다: 네임스페이스·파일 범위 네임스페이스는 `Name.ToString()`, 필드·이벤트 필드는 첫 변수의 `Identifier.ValueText`, `Identifier`가 있는 나머지는 `Identifier.ValueText`. 연산자·변환 연산자·인덱서는 `Identifier`가 없고 값을 정하지 않았으니(`R01` 범위 밖) `null`이 아닌 문자열이면 된다. 확장 블록(`extension(...) { }`)은 `Identifier` 속성이 있지만 값이 빈 토큰이어서 이 규칙대로 하면 빈 문자열이다(2026-12-10 Roslyn 5.12.0 실행으로 확인).
- `signature`는 `C01-E2`의 "signature" 정의대로 낸다: 시작 토큰의 `SpanStart`부터 끝 위치 직전까지의 원문 글자를 잘라, 공백 문자(`char.IsWhiteSpace`)가 이어진 곳을 한 칸으로 바꾸고 앞뒤 공백을 뗀다. 끝 위치는 노드에 있는 끝 기준들의 `SpanStart` 가운데 가장 작은 값이고, 하나도 없으면 노드의 끝(`Span.End`)이다. 끝 기준을 노드 종류별로 이렇게 대응시킨다: `BaseMethodDeclarationSyntax`(메서드·생성자·소멸자·연산자·변환 연산자)의 `Body`·`ExpressionBody`·`SemicolonToken`, 속성·인덱서·이벤트의 `AccessorList`와 `SemicolonToken`, 형식 선언·확장 블록·네임스페이스의 `OpenBraceToken`과 `SemicolonToken`, 필드·이벤트 필드의 첫 변수 `Initializer`와 `SemicolonToken`, 대리자의 `SemicolonToken`. 열거형 멤버는 끝 기준이 없어 노드의 끝까지다. 토큰이 `None`이면 없는 것으로 본다. 속성·인덱서의 `ExpressionBody`를 끝 기준에 넣을지는 위 대응에서 정하지 않았다(위험 1번).
- 꺼진 구간: `tree.GetRoot().DescendantTrivia()`에서 `SyntaxKind.DisabledTextTrivia`인 것마다 `{ line: 시작 줄 + 1, endLine: 끝 위치 줄 }`을 소스 순서로 모은다(`C01-I3`의 식).
- 응답은 `JsonObject`·`JsonArray`를 `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`을 쓰는 `JsonSerializerOptions`로 `ToJsonString`한 문자열이다(`FtpTools.JsonOptions`와 같다). 키 순서는 `C01-E2`·`C01-E3`·`C01-I3`·`C01-I4` 표의 순서다.

확인: 단계 8의 개요 시험이 통과

### 단계 4: `code_list_roots` (`C01-I2`, `R01-R3`)

- 등록 루트마다 `{ "name", "description" }`만 담은 배열을 돌려준다. `Path`는 어떤 필드에도 넣지 않는다. `description`이 없으면 JSON null이다.

확인: 단계 8의 `R01-A3` 시험이 통과

### 단계 5: `code_outline` (`C01-I3`, `R01-R4`~`R01-R8`, `R01-R14`~`R01-R16`)

- 매개변수는 `string? root = null`, `string? path = null`이다(스키마 필수로 두지 않고 본문에서 검사한다. `C01` 입출력 모양).
- 순서: 루트 찾기 → `path`가 null·빈 문자열이면 오류 → 경로 해석 → 파일이 아니거나(없음·폴더) 대상 파일이 아니면 오류 → 크기 상한을 넘으면 오류 → 읽기·구문 분석 → 응답을 만들어 글자 수가 50,000을 넘으면 오류. 모든 오류 메시지가 담을 것은 `C01` 공통 오류 표의 "메시지에 드는 것" 열이다.
- `inactiveLines`는 꺼진 구간이 하나도 없으면 키를 넣지 않는다(`R01-R8`).

확인: 단계 8의 개요 시험과 오류 시험이 통과

### 단계 6: `code_find_declarations` (`C01-I4`, `R01-R9`~`R01-R13`, `R01-R15`)

- 매개변수는 `string? root = null`, `string? name = null`, `string? path = null`, `int? limit = null`, `CancellationToken cancellationToken = default`다. `CancellationToken`은 스키마에 나오지 않는다(2026-12-10 복사본에서 확인). 파일 하나를 처리할 때마다 `ThrowIfCancellationRequested()`를 부른다.
- `name`이 null·빈 문자열이면 오류. `path`가 null·빈 문자열이면 루트 전체, 아니면 경로 해석 → 파일이면 대상 파일인지 보고, 폴더면 훑고, 둘 다 없으면 오류.
- 폴더 훑기: 폴더마다 `new EnumerationOptions { AttributesToSkip = 0 }`로 파일과 하위 폴더를 따로 나열한다. `EnumerationOptions`의 기본값은 `Hidden`·`System` 속성이 붙은 항목을 건너뛰어 숨김·시스템 폴더와 파일이 찾기에서 빠지기 때문이다(2026-12-10 net10.0 실행으로 확인). 이름이 `bin`·`obj`인 하위 폴더에는 들어가지 않는다(`R01-R10`). 파일은 모두 나열한 뒤 확장자가 `.cs`(대소문자 무시)인 것만 쓴다. `"*.cs"` 패턴은 쓰지 않는다. `EnumerationOptions`의 대소문자 규칙 기본값이 `PlatformDefault`라 대소문자를 가리는 OS에서는 `.CS` 파일을 놓치기 때문이다(`C01` 공통은 모든 OS에서 대소문자를 무시한다. 기본값은 2026-12-10 실행으로 확인).
- 파일마다: 크기 상한을 넘으면 건너뛴다(`R01-R11`). 아니면 읽고 구문 분석해 선언 트리를 앞에서부터 훑으며, `C01-E3`의 `container`(바깥 선언의 `name`을 `.`로 이은 것, 없으면 빈 문자열)를 함께 구해 `name`이 입력과 `StringComparison.Ordinal`로 같은 것을 센다. 찾은 수 전체는 `total`에 센다. `items`로 쓸 후보는 `limit`개까지만 들고 있는다.
- `limit`은 없으면 25, 1보다 작으면 1, 100보다 크면 100이다(`R01-R12`).
- 글자 수 상한(`R01-R13`): 후보 `k`개로 만든 최종 응답(`total`, `truncated`, `items`를 모두 넣은 JSON 문자열의 `Length`)이 50,000 이하인 가장 큰 `k`를 쓴다. `truncated`는 그 `k`가 `total`보다 작으면 true다. 후보를 뒤에서부터 줄여 가며 길이를 다시 재면 된다.
- 결과 항목의 순서는 정하지 않는다(`R01` 범위 밖). `inactiveLines`는 이 Tool에 넣지 않는다(`D01_05`).

확인: 단계 8의 찾기 시험과 오류 시험이 통과

### 단계 7: Tool 이름·힌트·설명 (`R01-R1`, `R01-R16`)

- 세 Tool 모두 `[McpServerTool(Name = "...", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]`다. 값은 `C01-I2`~`C01-I4`의 힌트와 같다. `UseStructuredContent`는 쓰지 않는다(응답이 JSON 문자열이다).
- `[Description]`은 한국어로, Tool이 하는 일과 응답 모양을 적는다. `code_outline`의 설명에는 작은 파일은 개요 대신 `Read`로 바로 읽는 것이 낫다는 안내를 넣는다(`R01-R16`). `code_find_declarations`의 설명에는 `name`이 대소문자까지 같은 선언만 찾고 부분 일치는 하지 않는다는 것, `limit`의 범위, 잘렸을 때 `truncated`가 true라는 것을 적는다. 매개변수마다 `[Description]`을 단다(`FtpTools`와 같은 방식).

확인: 단계 8의 `R01-A1`, `R01-A25` 시험이 통과

### 단계 8: 시험 (`R01-A1`~`R01-A25`)

- 아래 검증 방법의 표대로 시험 클래스·메서드를 만든다. 시험 입력은 시험 코드 안의 문자열로 만들고 임시 폴더의 파일로 쓴다. `.cs` 파일을 저장소에 두지 않는다(저장소의 `.cs`는 모두 컴파일되고 `R01-A7`의 대상이 되기 때문이다).
- 시험마다 임시 루트를 따로 만들고(`Path.GetTempPath()` 아래 GUID 폴더) 끝나면 지운다. 시험은 메서드 단위로 병렬 실행된다(`MSTestSettings.cs`).

확인: 절차 U가 실패 0

### 단계 9: 검증과 문서 맞춤

- 검증 방법 표대로 확인하고 `V01_01_코드_구조_개요_Tool_구현.html`에 적는다. 통과한 기준의 "최신 검증", 요구사항·계약 항목 상태, 스펙 "지금 동작"·"파일", 계약·결정의 "코드" 칸, 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절).
- 보고서의 "정해야 할 것"에 위험 1번의 항목별로 구현이 고른 동작을 적는다.

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

1. **문서가 정하지 않아 구현이 고르는 동작.** 아래는 승인된 문서만으로는 결과가 하나로 정해지지 않는다. 같은 점 가운데 속성의 식 본문, 루트 폴더 없음, `path`로 `obj` 폴더 직접 지정은 스펙 검토 1회차(2026-12-10)에서 지적 아님 참고로 나왔고 사용자가 고치지 않기로 했다(`R01` "검토" 절). 이 태스크는 정하지 않고 시험도 하지 않는다(시험 입력에 넣지 않는다). 구현은 한쪽을 고르고 무엇을 골랐는지 보고서의 "정해야 할 것"에 적어 사용자가 보게 한다.
   - 식 본문 속성·인덱서(`int P => x;`)의 `signature`: `C01-E2`는 식 본문 기준을 "메서드류"에만 적었다. 본문 앞에서 끊으면 `public int P`, 세미콜론 앞에서 끊으면 `public int P => x`다. 이 저장소에는 식 본문 속성이 32개, 식 본문 인덱서가 0개 있다(2026-12-10 직접 실행). 시험 입력에 식 본문 속성·인덱서를 넣지 않는다.
   - 등록한 루트 폴더가 실제로는 없을 때 `code_find_declarations`의 결과.
   - `path`가 `bin`·`obj`라는 이름의 폴더 자체이거나 그 안의 파일일 때의 결과, `bin`·`obj` 이름 비교의 대소문자.
   - 연산자·변환 연산자·인덱서의 `name`은 `R01` 범위 밖이어서 `null`이 아닌 문자열이면 된다.
   - 권한이 없거나 잠긴 파일·폴더를 만났을 때(`R01` 범위 밖). 폴더 나열은 접근할 수 없는 항목을 건너뛰는 `EnumerationOptions`의 기본값(`IgnoreInaccessible`)을 따른다.
2. **한 항목만으로 50,000자를 넘으면 `items`가 빈 배열이 된다.** `R01-R13`을 글자 그대로 따르면 그렇게 된다(`total`은 찾은 수, `truncated`는 true). 이 입력은 수용 기준에 없어 시험하지 않는다.
3. **`R01-A7`은 이 저장소의 `.cs` 전체를 읽는다.** 지금은 188개이고 구문 오류·전처리 지시문이 없다(2026-12-10 직접 실행: 구문 오류 0, 지시문 0, 가장 큰 파일 62,589바이트). 가장 큰 개요 길이는 `D01_01` 전제의 측정을 따른다. 앞으로 개요가 50,000자를 넘는 파일이 생기면 그 파일에서 이 시험이 실패한다. 저장소 루트를 못 찾는 환경(저장소 밖으로 복사한 시험 어셈블리)에서는 `Assert.Inconclusive`로 미확인이다.
4. **의존이 늘어난다.** `Microsoft.CodeAnalysis.CSharp`는 `Microsoft.CodeAnalysis.Common` 5.12.0과 `Microsoft.CodeAnalysis.Analyzers` 5.9.0을 함께 끌고 온다(2026-12-10 `dotnet list package --include-transitive`). 이 라이브러리를 쓰는 서버 프로젝트가 이 패키지를 함께 받는다. 세 패키지에 취약·deprecated 표시가 없는 것은 확인했다. 크기는 확인하지 않았다.
5. **큰 파일 시험은 디스크와 시간을 쓴다.** `R01-A18`, `R01-A22`는 5MiB 파일을 임시 폴더에 쓰고 구문 분석한다. 구문 분석 시간은 이 태스크에서 재지 않았다. 시험이 눈에 띄게 느리면(수 초 이상) 보고서에 적는다.
6. **검증 경로는 단위 테스트이고 실제 MCP 호출이 아니다.** 수용 기준이 "등록한 서버"를 시험 안에서 `AddMcpServer().WithCodeAnalysisTools(...)`로 만든 서버로 본다(`FtpRegistrationTests`와 같다). 배포된 Bizadm MCP 서버는 다른 저장소의 별도 프로그램이고 이 스펙의 수용 기준에 없으므로 보고서에 "검증 경로: 단위 테스트(실제 MCP 호출 아님)"로 적는다.

## 검증 방법

### 절차

- 절차 B: 저장소 루트에서 `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`. 지금 코드의 기준 결과는 경고 0·오류 0이다(2026-12-10 실행).
- 절차 P: `dotnet list src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj package --include-transitive --vulnerable`와 같은 명령의 `--deprecated`. 복사본(`Microsoft.CodeAnalysis.CSharp` 5.12.0 추가)에서 둘 다 "없습니다"가 나왔다(2026-12-10 실행).
- 절차 U: `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj --filter "FullyQualifiedName~Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis"`. 이 SDK(11.0.100)의 `dotnet test`는 프로젝트 경로를 그대로 받는다. 구현 전 코드의 전체 시험(`--filter` 없음)은 `통과 902, 건너뜀 12, 실패 0`이다(2026-12-10 실행). 구현 뒤 전체 시험도 한 번 돌려 실패 0인지 본다.

### 공통 시험 입력

- 임시 루트: 시험이 `Path.GetTempPath()` 아래에 만든 폴더를 `CodeRoot { Name, Path }`로 등록해 `new CodeAnalysisTools(new CodeAnalysisOptions { Roots = ... })`로 Tool을 만든다. 파일은 `File.WriteAllText`로 쓴다.
- 응답 읽기: `JsonNode.Parse`. 선언 수는 `members`까지 재귀로 센다.
- **F1**(파일 `Kinds.cs`). 아래 블록의 각 줄 앞 번호 칸(너비 3)은 줄 번호를 보이려는 것이라 파일에 넣지 않는다:

```
1  using System;
2  namespace Outer.Inner
3  {
4      /// <summary>doc</summary>
5      [Serializable]
6      [Obsolete]
7      public class Alpha<T> where T : class
8      {
9          private int _field = 1;
10         int implicitPrivate;
11         public event Action Raised;
12         public event Action Custom { add { } remove { } }
13         public int Prop { get; set; }
14         public int this[int index] { get { return index; } }
15         public Alpha() { }
16         ~Alpha() { }
17         public void Method(int a)
18         {
19         }
20         public static Alpha<T> operator +(Alpha<T> a, Alpha<T> b) { return a; }
21         public static implicit operator int(Alpha<T> a) { return 0; }
22         public delegate void Callback(int x);
23         public class Nested
24         {
25             public void Deep() { }
26         }
27     }
28     public struct Beta { }
29     public interface IGamma { void Do(); }
30     public enum Delta { One = 1, Two }
31     public record Eps(int X);
32     public record struct Zeta(int X);
33     public static class Ext
34     {
35         extension(string s)
36         {
37             public bool IsEmpty() => s.Length == 0;
38         }
39     }
40     public union Pet(int, string);
41 }
```

  F1의 줄 끝은 `\n`이고 마지막 줄 뒤에도 `\n`이 있다. 2026-12-10 Roslyn 5.12.0으로 분석한 결과(구문 오류 0, 줄 수 42): 선언을 트리 깊이 순서로 `kind name line-endLine`으로 적는다. 들여쓰기가 깊이다.

```
NamespaceDeclaration Outer.Inner 2-41
  ClassDeclaration Alpha 5-27
    FieldDeclaration _field 9-9
    FieldDeclaration implicitPrivate 10-10
    EventFieldDeclaration Raised 11-11
    EventDeclaration Custom 12-12
    PropertyDeclaration Prop 13-13
    IndexerDeclaration (이름 안 봄) 14-14
    ConstructorDeclaration Alpha 15-15
    DestructorDeclaration (이름 안 봄) 16-16
    MethodDeclaration Method 17-19
    OperatorDeclaration (이름 안 봄) 20-20
    ConversionOperatorDeclaration (이름 안 봄) 21-21
    DelegateDeclaration Callback 22-22
    ClassDeclaration Nested 23-26
      MethodDeclaration Deep 25-25
  StructDeclaration Beta 28-28
  InterfaceDeclaration IGamma 29-29
    MethodDeclaration Do 29-29
  EnumDeclaration Delta 30-30
    EnumMemberDeclaration One 30-30
    EnumMemberDeclaration Two 30-30
  RecordDeclaration Eps 31-31
  RecordStructDeclaration Zeta 32-32
  ClassDeclaration Ext 33-39
    ExtensionBlockDeclaration (빈 문자열) 35-38
      MethodDeclaration IsEmpty 37-37
  UnionDeclaration Pet 40-40
```

- **F2**(파일 `Scoped.cs`): `namespace FS.Sub;`, 빈 줄, `class K { }`(줄 끝 `\n`). 기대: `FileScopedNamespaceDeclaration FS.Sub 1-3`, 그 안에 `ClassDeclaration K 3-3`.
- **문서 주석 파일 D**: `class D`, `{`, `    /// <summary>m</summary>`, `    public void M() { }`, `}`. 기대: `M`의 `line`·`endLine`은 4·4.
- **여러 줄 매개변수 파일 P**: `class C`, `{`, `    public void M(`, `        [FromBody] string a,`, `        int  b = 3)`(`int`과 `b` 사이 공백 둘), `    {`, `    }`, `}`. 기대: `M`의 `signature`가 `public void M( [FromBody] string a, int b = 3)`(2026-12-10 실행으로 확인).
- **signature 기대표**(2026-12-10 `C01-E2` 정의대로 자른 결과. 선언 원문 → `signature`):

| 끝 기준 | 선언 원문 | 기대 `signature` |
| --- | --- | --- |
| 본문 | `[Obsolete("y")]` 줄 뒤 `public static async Task<int> M<T>(int a, T b) where T : class`와 `{ ... }` | `public static async Task<int> M<T>(int a, T b) where T : class` |
| 본문 | `public C() : base() { }` | `public C() : base()` |
| 본문 | `~C() { }` | `~C()` |
| 본문 | `public static implicit operator int(C c) { return 1; }` | `public static implicit operator int(C c)` |
| 식 본문 | `public int Twice(int x) => x * 2;` | `public int Twice(int x)` |
| 식 본문 | `public static C operator +(C x, C y) => x;` | `public static C operator +(C x, C y)` |
| 접근자 목록 | `public int P { get; set; } = 5;` | `public int P` |
| 접근자 목록 | `public int this[int i] { get { return i; } }` | `public int this[int i]` |
| 접근자 목록 | `public event Action Ev { add { } remove { } }` | `public event Action Ev` |
| 여는 중괄호 | `public sealed class C<T> : Base, IX where T : class`와 `{ }` | `public sealed class C<T> : Base, IX where T : class` |
| 여는 중괄호 | `namespace A.B { }` | `namespace A.B` |
| 여는 중괄호 | `enum E { A = 1, B }` | `enum E` |
| 여는 중괄호 | `interface I { void M(); }` | `interface I` |
| 여는 중괄호 | `public record R2(int X) { }` | `public record R2(int X)` |
| 여는 중괄호 | `extension(string s) { }` | `extension(string s)` |
| 첫 변수 초기화 | `private int _x = 5;` | `private int _x` |
| 첫 변수 초기화 | `public static readonly string[] Arr = ["a"];` | `public static readonly string[] Arr` |
| 끝 세미콜론 | `int f;` | `int f` |
| 끝 세미콜론 | `public event Action Ev2;` | `public event Action Ev2` |
| 끝 세미콜론 | `public abstract void Abs(int x);` | `public abstract void Abs(int x)` |
| 끝 세미콜론 | `public delegate void D(int x);` | `public delegate void D(int x)` |
| 끝 세미콜론 | `public record R(int X);` | `public record R(int X)` |
| 끝 세미콜론 | `public record struct RS(int X);` | `public record struct RS(int X)` |
| 끝 세미콜론 | 파일 범위 네임스페이스 `namespace F.G;` | `namespace F.G` |
| 끝 기준 없음 | 열거형 멤버 `A = 1`, `B` | `A = 1`, `B` |
| 특성 제외 | `[Obsolete("x")]` 줄 뒤 `public static class S` 와 `{ }` | `public static class S` |

  멤버 선언은 클래스 안에, 네임스페이스·형식 선언은 최상위나 네임스페이스 안에 둔다. 한 파일에 섞어도 구문 오류 0이면 된다.
- **파일 상태 도우미 입력**: 크기 상한 시험의 큰 파일은 첫 줄 `class Target { }`, 이어 `//`로 시작하는 줄들로 채워 바이트 수를 맞춘 ASCII 파일이다. 상한 초과는 5,242,881바이트, 상한 정확히는 5,242,880바이트다.
- **오류 메시지의 상한 표기**: `C01`이 표기를 정하지 않으므로, 메시지에 크기 상한이 `5242880`·`5,242,880`·`5MiB`·`5 MiB` 가운데 하나로, 글자 수 상한이 `50000`·`50,000` 가운데 하나로 들어 있으면 든 것으로 본다.

### 검증 방법 표

시험 클래스는 모두 네임스페이스 `Biz.Bizadm.MCP.ToolKit.Tests.CodeAnalysis`에 있다. 종류는 모두 단위 테스트이고 실행은 절차 U다(`R01-A7`의 기준도 같다). `Tool`은 임시 루트를 등록한 `CodeAnalysisTools`이고, 아래 "outline"·"find"는 그 Tool의 `code_outline`·`code_find_declarations` 메서드다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R01-A1` | 단위 테스트 | `CodeAnalysisRegistrationTests#WithCodeAnalysisTools_RegistersThreeToolsWithSchemaAndHints` | 없음 | `ServiceCollection`에 `AddMcpServer().WithCodeAnalysisTools(루트 1개)` → `GetServices<McpServerTool>()`에서 이름이 `code_`로 시작하는 Tool을 모은다 | 이름이 정확히 `code_find_declarations`, `code_list_roots`, `code_outline`. 입력 스키마 `properties` 이름은 각각 (`limit`, `name`, `path`, `root`), (빈 객체 `{}`), (`path`, `root`)이고 셋 다 스키마에 `required`가 없다(`CancellationToken`은 스키마에 나오지 않고, 인자 없는 Tool의 스키마는 `properties`가 빈 객체다. 2026-12-10 복사본에서 확인). `ReadOnlyHint` true, `IdempotentHint` true, `DestructiveHint` false, `OpenWorldHint` false가 셋 모두 |
| `R01-A2` | 단위 테스트 | `CodeAnalysisRegistrationTests#WithCodeAnalysisTools_InvalidRoots_Throws`(`[DataRow]`), `#WithCodeAnalysisTools_NullArguments_Throw` | 유효한 기준 루트 `Name=a`, `Path=Path.GetTempPath()` | 기준 루트에서 한 값만 바꿔 등록한다. 행: `Roots`가 null, 빈 목록, null 항목이 든 목록, `Name` null·`""`, 같은 이름 `a`와 `A` 둘, `Path` null·`""`·`"relative/dir"`. 그리고 `builder`가 null, `configure`가 null | 앞 행들은 `ArgumentException`(정확히 그 형식), 마지막 둘은 `ArgumentNullException`이며 모두 등록 때 던져진다 |
| `R01-A3` | 단위 테스트 | `CodeListRootsTests#ListRoots_ReturnsNameAndDescriptionOnly` | 루트 `main`(`Description=메인`, `Path`에 고유한 폴더 이름 `secret-root-xyz` 포함), `second`(설명 없음). 폴더는 없어도 된다 | list roots 호출 | 배열 2개. 각 항목의 키가 `name`, `description` 둘뿐이고 `second`의 `description`은 JSON null. 응답 문자열에 `secret-root-xyz`가 없고 `Path` 값 전체도 없다 |
| `R01-A4` | 단위 테스트 | `CodeOutlineTests#Outline_MatchesSyntaxTreeStructure` | 임시 루트에 F1, F2 | 각 파일을 outline → 같은 글을 `CSharpSyntaxTree.ParseText`한 트리에서 `DescendantNodes().OfType<MemberDeclarationSyntax>()`(`GlobalStatementSyntax`·`IncompleteMemberSyntax` 제외)를 소스 순서로 모아 노드마다 (선언 조상 수, `kind`, 시작 줄)를 얻는다. 개요도 `declarations`를 앞에서부터 깊이 우선으로 훑어 (깊이, `kind`, `line`)을 얻는다 | 두 목록이 같다(순서·깊이 포함). 개요의 최상위는 F1이 `NamespaceDeclaration` 하나, F2가 `FileScopedNamespaceDeclaration` 하나 |
| `R01-A5` | 단위 테스트 | `CodeOutlineTests#Outline_LinesAndParseErrors_MatchTree`, `#Outline_SyntaxErrorFile_ReportsParseErrors` | F1, 그리고 `class A { void M( { }` 파일 | 각 파일 outline → 같은 글의 트리에서 `GetText().Lines.Count`와 `GetDiagnostics()`의 `Severity == Error` 수를 얻는다 | `lines`·`parseErrors`가 트리 값과 같다. F1은 42와 0이고, 깨진 파일의 `parseErrors`는 1 이상 |
| `R01-A6` | 단위 테스트 | `CodeOutlineTests#Outline_SameForThreeEncodings` | 글 `// 한글 주석\nclass 가나 { }\n`을 BOM 없는 UTF-8(`new UTF8Encoding(false)`), BOM 있는 UTF-8(`new UTF8Encoding(true)`), BOM 있는 UTF-16 LE(`new UnicodeEncoding(false, true)`)로 쓴 파일 셋 | 세 파일 outline → 응답에서 `path` 키를 뺀다 | 세 응답이 `JsonNode.DeepEquals`로 같고, `class` 항목의 `name`이 `가나`다 |
| `R01-A7` | 단위 테스트 | `CodeAnalysisRepositoryTests#Outline_DeclarationCountMatchesTree_ForEveryRepositoryFile` | 시험 어셈블리 폴더에서 위로 올라가며 `Biz.Bizadm.MCP.ToolKit.slnx`가 있는 폴더를 찾아 루트로 등록. 못 찾으면 `Assert.Inconclusive` | 루트 아래 `*.cs`를 모두 나열하고, 상대 경로 조각 중에 `bin`·`obj`가 있는 것을 뺀다. 파일마다 outline의 선언 항목 수(`members` 재귀 포함)와, 같은 글 트리의 `MemberDeclarationSyntax` 후손 수(`GlobalStatementSyntax`·`IncompleteMemberSyntax` 제외)를 비교한다 | 파일이 1개 이상이고 모든 파일에서 두 수가 같다. 실패 메시지에 어긋난 파일 경로와 두 수를 넣는다. 구현 전 저장소로는 188개, 선언 2,105개다(2026-12-10 진단) |
| `R01-A8` | 단위 테스트 | `CodeOutlineTests#Outline_IncludesPrivateAndImplicitPrivateMembers` | F1 | outline | `Alpha`의 `members`에 `_field`(`private`)와 `implicitPrivate`(접근 한정자 없음) 항목이 있다 |
| `R01-A9` | 단위 테스트 | `CodeOutlineTests#Outline_KindNameAndLines_MatchRoslyn` | F1, F2 | outline | 위 F1 기대 목록·F2 기대와 `kind`·`name`·`line`·`endLine`이 같다. `IndexerDeclaration`·`DestructorDeclaration`·`OperatorDeclaration`·`ConversionOperatorDeclaration`은 `name`을 보지 않는다. F1·F2에 나오는 `kind`는 22가지(`SyntaxKind` 기준, F1의 위 목록 21가지와 F2의 `FileScopedNamespaceDeclaration`)다. 시험은 이 22가지가 모두 나왔는지도 확인한다 |
| `R01-A10` | 단위 테스트 | `CodeOutlineTests#Outline_StartLineIncludesAttributesNotDocComment` | F1, 문서 주석 파일 D | 각각 outline | F1 `Alpha`의 `line` 5·`endLine` 27(문서 주석 줄 4는 범위 밖). D의 `M`은 `line` 4·`endLine` 4 |
| `R01-A11` | 단위 테스트 | `CodeOutlineTests#Outline_Signature_CutsAtEndCriteria`(`[DataRow]`로 기대표의 행마다) | signature 기대표의 선언 원문을 담은 파일 | 행마다 그 선언이 든 최소 파일을 outline해 해당 선언 항목을 찾는다 | `signature`가 기대표와 정확히 같고, 특성 목록(`[Obsolete(...)]` 등)이 들어 있지 않다. 표의 끝 기준 여섯 종류(본문, 식 본문, 접근자 목록, 여는 중괄호, 첫 변수 초기화, 끝 세미콜론)가 모두 한 행 이상 있다 |
| `R01-A12` | 단위 테스트 | `CodeOutlineTests#Outline_Signature_KeepsParameterAttributesAndCollapsesWhitespace` | 여러 줄 매개변수 파일 P | outline | `M`의 `signature`가 `public void M( [FromBody] string a, int b = 3)`와 정확히 같다(`[FromBody]`가 남고 줄바꿈·들여쓰기·`int  b`의 두 칸 공백이 한 칸) |
| `R01-A13` | 단위 테스트 | `CodeOutlineTests#Outline_DisabledIfBranch_ReportedInInactiveLines` | 파일: `class K`, `{`, `#if DEBUG`, `    void OnlyDebug() { }`, `    void AlsoDebug() { }`, `#else`, `    void OnlyRelease() { }`, `#endif`, `}`(줄 끝 `\n`) | outline | `K`의 `members`에 `OnlyRelease`만 있고 `OnlyDebug`·`AlsoDebug`는 없다. `inactiveLines`가 항목 하나 `{ "line": 4, "endLine": 5 }`다(`#if DEBUG`는 3줄, `#else`는 6줄) |
| `R01-A14` | 단위 테스트 | `CodeFindDeclarationsTests#Find_SameNameInTwoFiles_ExactMatchOnly` | 파일 `a.cs`(`class Target { }`), `sub/b.cs`(`class Target { }`), `c.cs`(`class target { }`, `class TargetX { }`, `class XTarget { }`) | find(`name=Target`) | `total` 2, `items` 2개이고 `path`가 `a.cs`·`sub/b.cs`다. `target`·`TargetX`·`XTarget`은 없다 |
| `R01-A15` | 단위 테스트 | `CodeFindDeclarationsTests#Find_ItemsMatchOutlineAndContainerIsOuterNames` | 파일 `Nest.cs`: `namespace N1.N2`, `{`, `    public class Outer`, `    {`, `        public class Inner`, `        {`, `            public void Target() { }`, `        }`, `        public void Target(int x) { }`, `    }`, `}`. 파일 `Top.cs`: `class Target { }` | find(`name=Target`)와 `Nest.cs`·`Top.cs` outline | `items` 3개. `Nest.cs`의 둘은 `container`가 `N1.N2.Outer.Inner`, `N1.N2.Outer`, `Top.cs`는 빈 문자열. 항목마다 `kind`·`name`·`line`·`endLine`·`signature`가 그 파일 outline에서 같은 `line`·`kind`인 항목과 같다 |
| `R01-A16` | 단위 테스트 | `CodeFindDeclarationsTests#Find_PathSelectsScope`, `#Find_IncludesHiddenAndDotPrefixedEntries` | 트리 T: 루트에 `a.cs`, `sub/b.cs`, `sub/deep/c.cs`, `sub/U.CS`, `other/d.cs`(전부 `class Target { }` 하나). 트리 H(별도 루트): `v.cs`, `.dot/e.cs`, `.dotfile.cs`(전부 `class Target { }` 하나). `OperatingSystem.IsWindows()`이면 H에 `hid/f.cs`, `hidf.cs`, `sys/g.cs`를 더하고 `File.SetAttributes`로 폴더 `hid`와 파일 `hidf.cs`에 `Hidden`, 폴더 `sys`에 `System`을 준다. 다른 OS에서는 속성을 주지 않는다 | 첫 메서드: find(`name=Target`)를 트리 T에서 `path` 생략, `""`, `sub`, `sub/b.cs`, `other`로. 둘째 메서드: 트리 H에서 find(`name=Target`)를 `path` 생략으로 | 첫 메서드: `path` 생략·`""`은 `total` 5. `sub`는 3(`sub/b.cs`, `sub/deep/c.cs`, `sub/U.CS`). `sub/b.cs`는 1이고 그 파일뿐. `other`는 1이고 `other/d.cs`뿐. 확장자가 `.CS`인 파일도 나온다. 둘째 메서드: `total`이 H에 만든 파일 수(Windows 6, 다른 OS 3)와 같고 `items`의 `path`에 만든 파일이 모두 있다 |
| `R01-A17` | 단위 테스트 | `CodeFindDeclarationsTests#Find_SkipsBinAndObjAtAnyDepth` | 트리 T에 더해 `bin/e.cs`, `obj/f.cs`, `sub/bin/g.cs`, `sub/deep/obj/h.cs`, `sub/obj/i/j.cs`(전부 `class Target { }`) | find(`name=Target`)를 `path` 생략, `sub`로 | `path` 생략은 `total` 5, `sub`는 3이고 `path`에 `bin`·`obj` 조각이 든 항목이 없다 |
| `R01-A18` | 단위 테스트 | `CodeFindDeclarationsTests#Find_FileOverSizeLimit_IsSkippedWithoutError` | `ok.cs`(`class Target { }`), `big.cs`(5,242,881바이트, 첫 줄 `class Target { }`), `edge.cs`(5,242,880바이트, 첫 줄 `class Target { }`) | find(`name=Target`)를 `path` 생략과 `path=big.cs`로 | 오류 없이 끝난다. `path` 생략은 `total` 2(`ok.cs`, `edge.cs`), `big.cs`는 없다. `path=big.cs`는 `total` 0, `items` 빈 배열 |
| `R01-A19` | 단위 테스트 | `CodeFindDeclarationsTests#Find_LimitAndTruncated`(`[DataRow]`) | 파일 하나에 메서드 `Target`을 매개변수만 달리해 30개(`public void Target(int p0) { }`…) | find(`name=Target`, `limit`=10 / 30 / 100) | 10: `items` 10개, `total` 30, `truncated` true. 30: 30개, 30, false. 100: 30개, 30, false |
| `R01-A20` | 단위 테스트 | `CodeFindDeclarationsTests#Find_LimitIsClamped`(`[DataRow]`) | 파일 하나에 같은 모양의 `Target` 메서드 150개 | find(`name=Target`)를 `limit` 생략, 0, -5, 1, 100, 101, 1000으로 | `items` 수가 차례로 25, 1, 1, 1, 100, 100, 100이고 `total`은 늘 150, `truncated`는 늘 true |
| `R01-A21` | 단위 테스트 | `CodeFindDeclarationsTests#Find_ResponseOver50000Chars_TruncatesAtLimit` | 파일 120개 `f000.cs`~`f119.cs`. 파일마다 같은 글: `public class Host { public void Target(`, `int p00, int p01, … int p69`(매개변수 70개를 한 줄에), `) { } }`. 파일 경로 길이·줄 번호가 모두 같아 `items`의 항목 JSON 길이가 전부 같다 | find(`name=Target`, `limit=100`) | 응답 `Length`가 50,000 이하, `total` 120, `truncated` true, `items` 수가 100보다 작다. 마지막 항목의 JSON 문자열 길이를 `m`이라 하면 `응답 Length + 1 + m`이 50,000보다 크다(항목을 하나 더 넣으면 넘는다) |
| `R01-A22` | 단위 테스트 | `CodeOutlineTests#Outline_OverFileSizeLimit_Throws`, `#Outline_OverResponseLimit_Throws` | 파일 `big.cs`(5,242,881바이트), `edge.cs`(5,242,880바이트, 첫 줄 `class A { }`), `huge.cs`(`class H`, `{`, 이어 필드 `public int F0001;`…`F1000;`을 한 줄씩, `}`) | 각각 outline | `big.cs`는 `McpException`이고 메시지에 `big.cs`와 크기 상한이 있다. `huge.cs`는 `McpException`이고 메시지에 `huge.cs`와 글자 수 상한이 있다. `edge.cs`는 오류 없이 개요를 돌려준다 |
| `R01-A23` | 단위 테스트 | `CodeAnalysisErrorTests#ToolFailsWithMcpExceptionAndExpectedMessage`(`[DynamicData]`로 아래 행) | 루트 `main`(`a.cs`: `class A { }`, 폴더 `sub`(안에 파일 하나), `note.txt`)과 `second`(빈 폴더). 행마다 오류 한 가지만 일으키는 입력 | 아래 행의 Tool을 부른다 | 모두 `Assert.ThrowsExactly<McpException>`이고 메시지가 아래 "든 것"을 포함한다. (1) root null·`""`, outline(`path=a.cs`)·find(`name=A`): `main`, `second`. (2) root `nope`, 같은 두 Tool: `nope`, `main`, `second`. (3) outline·find(`name=A`, `path`가 아래 값): `C:/x/a.cs`, `C:\x\a.cs`, `../a.cs`, `sub/../a.cs`, `..\a.cs`, `sub./a.cs`, `sub /a.cs`, `" "`, `/`: 받은 `path` 원문 그대로. (4) outline `path` null·`""`: 예외만 보고 메시지는 보지 않는다. (5) outline `path=missing.cs`, `path=sub`(폴더): 받은 경로. (6) find `path=missing`, `path=sub/missing.cs`: 받은 경로. (7) outline·find `path=note.txt`: 받은 경로. (8) outline `path=big.cs`(5,242,881바이트, `main`에 추가): 경로와 크기 상한. (9) outline `path=huge.cs`(`R01-A22`의 입력): 경로와 글자 수 상한. (10) find `name` null·`""`: 예외만 본다. 상한 표기는 위 "오류 메시지의 상한 표기"를 따른다 |
| `R01-A24` | 단위 테스트 | `CodeOutlineTests#Outline_NoDirectives_OmitsInactiveLinesKey` | F1(전처리 지시문 없음) | outline | 응답 JSON 최상위에 `inactiveLines` 키가 없다 |
| `R01-A25` | 단위 테스트 | `CodeAnalysisRegistrationTests#CodeOutline_Description_TellsToReadSmallFilesDirectly` | `R01-A1`과 같은 등록 | `code_outline`의 `ProtocolTool.Description`을 읽는다 | 설명에 `작은 파일`과 `Read`가 모두 들어 있다 |

보조 시험(수용 기준에 매이지 않는 `C01-I1`·`C01-E1` 항목): `CodeAnalysisRegistrationTests#WithCodeAnalysisTools_ReturnsSameBuilder`(`C01-I1` 출력), `#WithCodeAnalysisTools_RegisteredRootsAreNotAffectedByLaterChanges`(`C01-E1` 불변 조건: 등록 뒤 원래 `CodeRoot`의 `Name`·`Path`를 바꿔도 등록된 `CodeAnalysisOptions`의 값이 그대로). 둘 다 통과해야 절차 U가 통과다.

## 원칙 점검

- 적용 규칙: `workflow/spec-driven.md`(승인된 `R01-R1`~`R01-R16`만 구현, 이 스펙의 진행 범위 밖 항목은 더하지 않음, 커밋·push는 사용자 승인 뒤), `workflow/code-naming.md`(영어 식별자·시험 이름, 규칙·절차를 이유로 드는 주석 없음), `workflow/ownership-design.md`(`CodeDeclaration`은 불변 값, 등록 옵션은 복사본이고 읽기 전용으로 내보냄, 파일 스트림을 직접 열지 않고 `File.ReadAllText`가 닫음, 가변 정적 상태 없음), `dotnet/project-creation.md`(새 프로젝트 없음, 기존 MSTest·`net10.0`·`Directory.Packages.props` 중앙 관리), `dotnet/nuget-package-selection.md`(`Microsoft.CodeAnalysis.CSharp` 5.12.0은 nuget.org 안정 버전 가운데 가장 높고 `net10.0` 의존 그룹이 있으며 `nuget_check_vulnerabilities`에서 취약 false·deprecated false, 전이 패키지도 `dotnet list package --vulnerable --deprecated`에서 없음. 2026-12-10 확인), `workflow/repository-content.md`(문서·코드에 저장소 기준 상대 경로만, 개인 경로·계정 없음), `git/commit-message.md`(`feat: [code-analysis/T01_01] #9 ...`), `git/github-issue.md`(커밋에 `#9` 참조, 이슈 종결은 반영·승인 뒤), `shell/powershell-windows.md`(검증 명령은 `dotnet`이라 셸 문법에 기대지 않음), 전역 `mcp-verification.md`(위험 6번대로 검증 경로를 보고서에 적음). 저장소 규칙 파일(`CLAUDE.md`·`AGENTS.md`)은 없다.
- 충돌: `workflow/ownership-design.md`의 "예상할 수 있는 실패는 반환값으로"와 달리 Tool은 `McpException`을 던진다. 저장소의 다른 Tool이 그렇게 하고 `C01` 공통 오류 표가 `McpException`을 정한다. `dotnet/nuget-pack.md`는 패키징을 하지 않아 해당 없음. `portable-python.md`는 Python을 쓰지 않아 해당 없음.
