---
출처: R02-R1, R02-R2, R02-R4, R02-R5, R02-R6, R02-R7, R02-R8, R02-R9, R02-R10, R02-R11, R02-R12, R02-R13, R02-R14, R02-R15, R02-R16, R02-R17, R02-R18, R02-R22, R02-R23, R02-R24, R02-R25, R02-R26, R02-R27, R02-R30, D02_01, D02_02, D02_03, D02_04, D02_06
상태: 끝남
태스크 검토: 끝남(4회차, 2026-12-11)
구현 후 검토: 중단(2회차, 2026-12-11, 사용자 요청)
---

# T02_01 등록·작업 공간·참조 찾기 Tool 구현

이 태스크는 `R02` 구현의 앞 절반이다. 등록 확장 메서드, 루트별 작업 공간 캐시(열기·다시 열기·문서 갈아 끼우기·취소), 위치 해석, `code_find_references`, `code_semantic_list_roots`를 만든다. `code_symbol_info`와 세 Tool 등록 확인은 `T02_02`, 배포 확인과 `ReadMe.md`는 `T02_03`이다. 셋은 이 순서로 하나씩 한다(같은 파일을 겹쳐 고치기 때문이다: 이 태스크가 만든 `CodeSemanticTools.cs`·`CodeSemanticTestSupport.cs`를 `T02_02`가 이어 고친다).

## 읽을 것

- 요구사항: 위 출처의 `R02-Rn`(표의 "일감" 열은 모두 #10)
- 수용 기준: 아래 "검증 방법 표"의 `R02-A`
- 결정: `D02_01`~`D02_04`, `D02_06`
- 계약: `C02-E1`, `C02-I1`, `C02-I2`, `C02-I4`, `C02` "공통"(용어·입출력 모양·오류 표)
- 스펙 `R02`의 "전제"와 "범위 밖"(반영하지 않는 디스크 변경, 보장하지 않는 것)
- 따라 만들 기존 코드: `src/Biz.Bizadm.MCP.ToolKit/CodeAnalysisMcpServerBuilderExtensions.cs`(등록·검증·복사본), `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeAnalysis/CodeAnalysisTools.cs`(Tool 힌트·JSON 응답·50,000자 줄이기), `src/Biz.Bizadm.MCP.ToolKit/NuGet/NuGetFeedClient.cs`와 `NuGetMcpServerBuilderExtensions.cs`(`IDisposable`인 상태 보유 서비스를 `AddSingleton(sp => new ...)`로 등록하는 방식), `src/Biz.Bizadm.MCP.ToolKit/Tools/NuGet/NuGetTools.cs`(Tool 클래스가 `IServiceProvider`로 서비스를 꺼내는 방식), `src/Biz.Bizadm.MCP.ToolKit/AgentResource/AgentResourcePath.cs`(경로 해석), `src/Biz.Bizadm.MCP.ToolKit/Relay/McpRelayValidation.cs`(목록·null 항목 검사), `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeAnalysis/CodeAnalysisTestSupport.cs`·`CodeAnalysisRegistrationTests.cs`(임시 폴더·등록·힌트 시험 모양)

## 고칠 파일

새 파일(이름은 제안이며, 폴더·네임스페이스 규칙은 `CodeAnalysis`와 같다. 옵션·내부 형식은 네임스페이스 `Biz.Bizadm.MCP.ToolKit.CodeSemantic`, Tool은 `Biz.Bizadm.MCP.ToolKit.Tools.CodeSemantic`):

- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeSemanticOptions.cs`, `CodeSemanticRoot.cs`: `C02-E1`
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeWorkspaceCache.cs`: 내부 `IDisposable`. 루트별 작업 공간 열기·다시 열기·문서 갈아 끼우기·취소와 시험용 관찰·지연 지점
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeWorkspaceSnapshot.cs`: 내부. 한 호출이 쓰는 솔루션 스냅숏(솔루션, 작업 공간, 루트 폴더, 프로젝트 폴더 목록, `warnings`)과 그것을 쥐고 있다는 표시(`IDisposable`)
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeLocationResolver.cs`: 내부. `path`·`line`·`column`·`name`에서 위치와 위치의 심볼을 구한다
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeLocationClassifier.cs`: 내부. 소스 위치를 `files`/`definitions`에 넣을지, 어느 이유로 뺄지 가른다. `T02_02`도 쓴다
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeReferenceSearch.cs`: 내부. 스냅숏 하나로 `code_find_references` 응답 문자열을 만든다
- `src/Biz.Bizadm.MCP.ToolKit/CodeSemanticMcpServerBuilderExtensions.cs`: `C02-I1` `WithCodeSemanticTools`
- `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeSemantic/CodeSemanticTools.cs`: `C02-I2`, `C02-I4` Tool 둘(`C02-I3`은 `T02_02`가 더한다)
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeSemantic/` 아래 시험 파일: `CodeSemanticTestSupport.cs`(임시 작업 폴더·복원 실행·파일 쓰기·서버 만들기·위치 찾기 도우미), `CodeSemanticFixtures.cs`(아래 공통 시험 입력의 파일 묶음), `CodeSemanticRegistrationTests.cs`, `CodeSemanticListRootsTests.cs`, `CodeSemanticWorkspaceLifecycleTests.cs`, `CodeFindReferencesTests.cs`, `CodeFindReferencesExclusionTests.cs`, `CodeFindReferencesPositionTests.cs`
- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/V02_01_등록_작업_공간_참조_찾기_Tool_구현.html`: 검증 보고서

고치는 기존 파일:

- `Directory.Packages.props`: `Microsoft.CodeAnalysis.CSharp.Workspaces` 5.12.0, `Microsoft.CodeAnalysis.Workspaces.MSBuild` 5.12.0 `PackageVersion` 추가
- `src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj`: 버전 없는 `PackageReference` 둘 추가(`Workspaces.MSBuild`에는 `PrivateAssets="none"`)
- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/R02_참조_찾기와_심볼_정보.md`, `C02_계약.md`, `D02_01`~`D02_04`, `D02_06`: 검증 뒤 상태·"최신 검증"·"지금 동작"·"파일"·"코드" 칸·번호 대장(spec-driven 4절 문서 맞춤)

고치지 않는 것: `ReadMe.md`(`T02_03`), 패키지 `Version`·`PackageTags`·`Description`, 다른 Tool, `CodeAnalysis`(1단계) 코드.

## 할 일

### 단계 1: 패키지 참조

- `Directory.Packages.props`에 `Microsoft.CodeAnalysis.CSharp.Workspaces` 5.12.0과 `Microsoft.CodeAnalysis.Workspaces.MSBuild` 5.12.0을 더하고, 라이브러리 csproj에 버전 없는 `PackageReference`를 더한다. `Workspaces.MSBuild`는 `PrivateAssets="none"`을 준다(`D02_05`: 이 설정이 있어야 이 패키지를 참조한 호스트의 출력에 BuildHost 폴더가 따라간다). 두 버전은 nuget.org 안정 버전 가운데 가장 높고 `nuget_check_vulnerabilities`에서 취약 false·deprecated false다(2026-12-11 Bizadm MCP 도구 호출). 시험 프로젝트는 라이브러리를 `ProjectReference`로 참조하므로 Roslyn 형식과 BuildHost 폴더가 시험 출력에도 따라온다(2026-12-11 복사본에서 확인: 시험 프로젝트 `bin/Debug/net10.0`에 `BuildHost-net472`·`BuildHost-netcore`가 있음).

확인: 절차 B(빌드 경고 0·오류 0), 절차 P(취약·deprecated 없음), 절차 H(BuildHost 폴더)

### 단계 2: 옵션·루트·등록 (`C02-E1`, `C02-I1`, `R02-R2`)

- `CodeSemanticRoot`는 `Name`(string, 기본 빈 문자열), `SolutionPath`(string, 기본 빈 문자열), `Configuration`(string?), `Description`(string?)을 가진 `sealed class`, `CodeSemanticOptions`는 `IList<CodeSemanticRoot> Roots`(기본 빈 목록)를 가진 `sealed class`다. 공개 멤버에는 XML 문서 주석을 단다(없으면 `CS1591`이 나와 빌드 경고 0이 깨진다).
- `WithCodeSemanticTools`는 `WithCodeAnalysisTools`와 같은 순서로 쓴다: 인자 null 검사 → 옵션을 만들어 `configure` 호출 → 검사하며 복사본 만들기 → `AddSingleton(복사본)` → `AddSingleton(sp => new CodeWorkspaceCache(sp.GetRequiredService<CodeSemanticOptions>()))` → `WithTools<CodeSemanticTools>()` → 같은 `builder` 반환. 네임스페이스는 `Microsoft.Extensions.DependencyInjection`이다.
- 검사 항목과 예외 종류는 `C02-I1` 오류 표 그대로다: 목록이 null·0개는 `McpRelayValidation.RequireInstances`, null 항목은 `McpRelayValidation.NotNull`, `Name` 비었음, 이름 중복은 `StringComparer.OrdinalIgnoreCase`의 `HashSet`, `SolutionPath`는 `Path.IsPathFullyQualified`와 확장자(`.sln`·`.slnx`·`.csproj`, `StringComparison.OrdinalIgnoreCase`). 복사본의 `SolutionPath`는 `Path.GetFullPath` 결과이고 `Roots`는 `AsReadOnly()`로 내보낸다. 파일이 있는지는 보지 않는다.
- 상태를 가진 `CodeWorkspaceCache`는 DI 싱글톤으로 두고 `IDisposable`로 만든다. `CodeSemanticTools`는 `NuGetTools`처럼 `IServiceProvider`를 생성자로 받아 옵션과 캐시를 꺼낸다(Tool 클래스가 공개이고 캐시가 내부 형식이므로 생성자 인자로 캐시를 직접 받을 수 없다). 서비스 공급자를 `Dispose`하면 캐시가 닫히고 열린 작업 공간이 모두 닫힌다.

확인: 단계 9의 등록 시험(`R02-A2`)이 통과

### 단계 3: 작업 공간 캐시 (`R02-R4`~`R02-R12`, `R02-R24`~`R02-R26`, `R02-R30`, `C02` 공통 "작업 공간"·"열기"·"감시 파일"·".cs 목록"·"경고")

루트마다 상태 하나(열린 작업 공간 또는 없음, 진행 중인 열기 또는 없음, 루트별 비동기 잠금 `SemaphoreSlim(1)`)를 둔다. 캐시가 `internal`로 보이는 시험용 멤버(이름은 제안): `int OpenCount(string rootName)`(시작한 열기 수. 취소·실패한 열기도 센다), `bool IsLoaded(string rootName)`(열린 작업 공간이 있는가), `int WaiterCount(string rootName)`(진행 중인 열기를 기다리는 호출 수), `int OpenEndCount(string rootName)`(시작한 열기 가운데 끝난 수. 성공·실패·취소 모두 세고, 상태에 결과를 넣거나 정리를 마친 뒤에 센다), `Func<string, CancellationToken, Task>? OpenGate`(열기가 시작할 때 맨 먼저 `await`하며 열기의 취소 토큰을 받는다. 시험이 열기를 붙잡아 두거나 시작을 알아채는 데 쓴다). 운영 코드는 `OpenGate`를 설정하지 않는다.

`GetSnapshotAsync(루트, cancellationToken)`는 호출 하나가 쓸 스냅숏을 돌려주고, 열기 실패이면 `McpException`을 던진다. 순서:

1. 진행 중인 열기가 있고 취소 요청을 받지 않았으면 그 열기를 기다리는 호출로 들어간다(`R02-R7`). 그 열기가 이미 취소 요청을 받았으면(마지막 기다리던 호출이 취소된 직후) 새 열기를 시작한다.
2. 열린 작업 공간이 없으면 열기를 시작하고 기다리는 호출로 들어간다(`R02-R4`, `R02-R26`).
3. 열린 작업 공간이 있으면 잠금 안에서 아래 검사를 `R02-R9`, `R02-R24`, `R02-R8` 순서로 한다. `R02-R9`나 `R02-R24`에 걸리면 다시 열기를 시작하고 기다리는 호출로 들어간다(`R02-R6`).
   - `R02-R9`: 감시 파일(`SolutionPath` 파일, 작업 공간의 프로젝트 파일, 그 프로젝트 파일 폴더의 `obj/project.assets.json`)의 `File.GetLastWriteTimeUtc`가 열 때 기억한 값과 다르면(없음↔있음 포함, 파일이 없으면 "없음"으로 기억) 다시 연다.
   - `R02-R24`: .cs 목록(프로젝트 폴더마다 그 폴더 아래 대상 파일 가운데 그 폴더 바로 아래 `bin`·`obj` 폴더 아래가 아닌 것의 경로 모음. 폴더 이름 비교는 `OrdinalIgnoreCase`)이 열 때 기억한 목록과 `StringComparison.Ordinal`로 같은 모음이 아니거나, 작업 공간의 문서 가운데 열 때나 마지막으로 갈아 끼울 때 디스크에 파일이 있었는데 지금 없는 것이 있으면 다시 연다. 열 때와 마지막으로 갈아 끼울 때 모두 파일이 없던 문서는 보지 않는다.
   - `R02-R8`: 작업 공간의 문서마다 디스크 파일의 수정 시각이 기억한 값과 다르면(없음→있음 포함) 디스크 글을 읽어 `Solution.WithDocumentText`로 갈아 끼우고 기억한 값을 새 수정 시각으로 바꾼다. 디스크에 파일이 없는 문서는 갈아 끼우지 않는다. 같은 파일을 가리키는 문서가 여럿(대상 프레임워크마다 프로젝트 하나)이면 모두 갈아 끼운다.
4. 돌려줄 스냅숏은 위 검사까지 마친 뒤의 솔루션 하나다(`R02-R10`). 같은 루트의 호출이 겹쳐도 3번은 잠금 안에서 한 호출씩 한다.

열기 하나(`R02-R5`, `R02-R11`, `R02-R12`, `R02-R25`):

- 열기는 어느 호출의 취소 토큰도 아닌 열기 자신의 `CancellationTokenSource`로 돈다. 기다리는 호출이 취소되면 그 호출은 `OperationCanceledException`으로 끝나고 기다리는 호출 수가 줄며, 수가 0이 되면 열기의 토큰을 취소한다(`R02-R30`). 기다리는 호출이 하나라도 남아 있으면 취소하지 않는다. `OpenSolutionAsync`/`OpenProjectAsync`가 취소로 끝나면 `TaskCanceledException`이 나온다(2026-12-11 직접 실행: 열기 시작 300ms 뒤 취소해 539ms에 `TaskCanceledException`, BuildHost 프로세스가 남지 않음). 열기 자신의 취소는 열기 실패가 아니다. 취소로 끝난 열기는 만든 작업 공간을 닫고 상태에 아무것도 남기지 않는다.
- `MSBuildWorkspace.Create(속성)`에서 속성은 `Configuration` 옵션이 null·빈 문자열이 아니면 `Configuration`=그 값, 아니면 빈 사전이다. `RegisterWorkspaceFailedHandler`로 `Kind`가 `Failure`인 진단의 `Message`를 받는 순서대로 모은다(`warnings`용, 문자열 그대로). 확장자가 `.csproj`이면 `OpenProjectAsync`, 아니면 `OpenSolutionAsync`를 부르고, 둘 다 열기의 취소 토큰을 넘긴다. 시간 제한은 두지 않는다.
- 열기가 예외(취소 제외)로 끝나거나 열린 솔루션의 프로젝트 `Documents` 가운데 `FilePath`가 대상 파일인 문서가 하나도 없으면 열기 실패다. 만든 작업 공간을 닫고 그 루트에 아무것도 남기지 않으며(다시 열기였으면 전에 연 작업 공간도 닫고 지운다) 기다리던 호출 모두가 `McpException`으로 끝난다. 메시지는 루트 이름을 담고, 예외로 끝났으면 그 예외의 `Message`를 그대로 담는다(영어 문장 안에, 예: `Code root 'main' could not be opened: {Message}`). 문서가 없어서 실패한 메시지는 루트 이름과 그 이유 문장을 담는다.
- 열기가 끝나면 문서 글을 고정한다(위험 1번). 문서마다 먼저 수정 시각을 기억하고(디스크에 없으면 "없음"과 "있었는가=아니오"), 그다음 글을 읽어(`GetTextAsync`) `WithDocumentText`로 같은 글을 넣은 솔루션을 만든다. 디스크에 없는 문서는 글을 읽되 갈아 끼우지 않는다. 이렇게 하지 않으면 Roslyn이 문서 글을 처음 읽는 시점에 디스크를 읽어, 열기 뒤 바뀐 파일이 `R02-R8`을 거치지 않고 결과에 들어온다(2026-12-11 직접 실행: 열기 뒤 아직 읽지 않은 문서를 바꾸면 처음 읽을 때 바뀐 글이 보였고, 읽은 뒤 바꾸면 보이지 않았다).
- 열기가 끝난 직후 감시 파일의 수정 시각, .cs 목록, "작업 공간의 문서" 표(문서 ID, 수정 시각 또는 없음, 마지막에 디스크에 있었는가)를 기억한다.
- `warnings`는 기억해 둔다: 프로젝트 로딩 실패 메시지들, 그리고 작업 공간의 프로젝트 가운데 프로젝트 파일 폴더에 `obj/project.assets.json`이 없는 것의 프로젝트 파일(프로젝트 파일 경로가 `OrdinalIgnoreCase`로 같으면 한 번만)마다 그 프로젝트 파일의 절대 경로(`Project.FilePath`)를 담은 영어 문장 하나(예: `Project is not restored (no obj/project.assets.json): {경로}`). 로딩에 실패한 프로젝트도 솔루션에 프로젝트로 남으므로(2026-12-11 직접 실행: `Bad.csproj` 로딩 실패 뒤 `Projects`에 그 프로젝트가 문서 0개로 있음) 이 규칙에 따라 복원되지 않은 프로젝트로 센다.
- 다시 열기가 끝나 새 작업 공간으로 바뀌면 옛 작업 공간은 그것을 쥔 호출이 모두 끝난 뒤 닫는다(스냅숏이 쥐는 표시를 센다). 서버가 끝날 때(`Dispose`)는 열린 작업 공간을 모두 닫고, 진행 중인 열기는 취소한다.

확인: 단계 9의 작업 공간 수명 시험이 통과

### 단계 4: 위치 해석 (`C02` 공통 "경로 해석"·"위치"·"위치의 심볼"·오류 표, `R02-R13`, `R02-R22`)

`CodeLocationResolver`는 호출 입력과 스냅숏을 받아 `(문서, 위치, 위치의 심볼)`을 돌려주거나 `McpException`을 던진다. 순서(열기가 필요 없는 검사가 먼저이고, 둘 이상에 걸릴 때 어느 오류를 내는지는 정하지 않는다):

1. 열기 전: `root`(null·빈 문자열·모르는 이름은 `C02` 오류 표대로 등록된 루트 이름 전부를 담는다. 이름 비교는 `OrdinalIgnoreCase`), `path`(null·빈 문자열은 오류, 아니면 `AgentResourcePath.Normalize` → `AgentResourcePath.Resolve(루트 폴더, 정리한 경로, "code root")`. `Resolve`의 메시지에는 받은 경로가 없으므로 `McpException`을 잡아 받은 `path` 원문을 넣은 새 `McpException`으로 다시 던진다. 확장자가 `.cs`(대소문자 무시)가 아니면 오류), `line`이 null이면 오류, `column`과 `name`(null·빈 문자열은 주지 않은 것)이 둘 다 있거나 둘 다 없으면 오류. 루트 폴더는 `Path.GetDirectoryName(SolutionPath)`다.
2. `GetSnapshotAsync`(여기서 열기가 일어난다. 열기 실패는 이 호출의 오류다).
3. `path`의 문서: 스냅숏의 모든 프로젝트 `Documents` 가운데 `FilePath`가 절대 경로와 `OrdinalIgnoreCase`로 같은 것을 프로젝트 이름(`StringComparer.Ordinal`), 같으면 프로젝트 파일 경로(`StringComparer.Ordinal`) 순으로 모은다. 하나도 없거나 `File.Exists(절대 경로)`가 false이면 받은 경로를 담은 오류.
4. 줄 범위: 첫 문서의 줄 수보다 `line`이 크거나 1보다 작으면 받은 줄과 줄 수를 담은 오류. 줄 수에서 끝 줄바꿈 뒤의 빈 줄을 세는지(`"a\nb\n"`이 2줄인가 3줄인가)는 `C02`가 정하지 않았다(위험 2번). 구현이 고르고(`SourceText.Lines.Count`는 3, 줄바꿈 수 기준은 2) 보고서에 적는다.
5. `column`을 주었으면 열 범위(1부터 그 줄의 `TextLine.Span.Length`까지)를 보고(밖이면 받은 열과 그 줄의 글자 수를 담은 오류), 위치는 줄 시작+열−1이다. `name`을 주었으면 후보를 문서마다 구한다: 문서의 구문 루트에서 그 줄 범위에 `SpanStart`가 드는 `SyntaxKind.IdentifierToken` 가운데 `ValueText`가 `name`과 `StringComparison.Ordinal`로 같은 것(`@class`의 `ValueText`는 `class`이고 `SpanStart`는 `@` 자리이며, 그 자리에서도 `FindSymbolAtPositionAsync`가 심볼을 준다. 2026-12-11 직접 실행). 꺼진 `#if` 구간의 코드는 토큰이 아니라서 후보가 없다. 문서 주석 안의 토큰을 후보로 보는지는 `C02`가 정하지 않았다(위험 2번).
6. 위치의 심볼은 문서의 `GetSemanticModelAsync`와 위치를 `SymbolFinder.FindSymbolAtPositionAsync(모델, 위치, 스냅숏의 작업 공간)`에 주어 얻는다. 문서가 여럿이면 `C02` 공통 "위치의 심볼"의 순서·넘어가기 규칙을 그대로 따른다: 넘어가는 문서는 `column`이면 심볼이 null인 문서, `name`이면 후보가 없거나 후보의 심볼이 모두 null인 문서이고, 그 밖의 첫 문서의 결과를 쓴다. 후보 심볼이 `SymbolEqualityComparer.Default`로 서로 다르면 받은 이름·줄·심볼이 null이 아닌 후보의 열 전부를 담은 오류, 모두 같으면 열이 가장 앞인 후보 시작이 위치다. 모든 문서를 넘어갔으면 `name`이고 어느 문서에도 후보 토큰이 없을 때만 받은 이름·줄을 담은 오류, 그 밖에는 받은 줄과 받은 열 또는 이름을 담은 오류다.
- 시험은 대상 프레임워크가 둘인 프로젝트(문서 둘)에서 이 규칙을 `R02-A36`·`R02-A49`·`R02-A54`·`R02-A55`로 본다. 문서 둘이 서로 다른 글(`#if`)을 보는 것은 2026-12-11 직접 실행으로 확인했다.

확인: 단계 9의 위치 시험이 통과

### 단계 5: `code_find_references` (`C02-I2`, `R02-R13`~`R02-R18`, `R02-R22`, `R02-R27`)

- 매개변수는 `string? root = null`, `string? path = null`, `int? line = null`, `int? column = null`, `string? name = null`, `int? limit = null`, `CancellationToken cancellationToken = default`이고 메서드는 `Task<string> FindReferences(...)`다(Tool 이름은 `[McpServerTool(Name = "code_find_references", ...)]`로 정한다). `CancellationToken`은 스키마에 나오지 않는다.
- 본문: 단계 4의 1번 → `GetSnapshotAsync` → 이후 단계를 하는 `CodeReferenceSearch`(스냅숏과 입력을 받아 응답 문자열을 만든다. 디스크를 읽지 않는다. 줄의 `text`도 스냅숏의 글에서 얻는다. 시험이 스냅숏을 얻은 뒤 디스크를 바꿔도 결과가 스냅숏을 따라야 하기 때문이다, `R02-R10`). 스냅숏은 응답을 다 만든 뒤 놓는다.
- 쓰는 곳: `SymbolFinder.FindReferencesAsync(위치의 심볼, 스냅숏의 솔루션, 취소 토큰)`의 모든 `ReferencedSymbol.Locations`의 `Location`(소스 위치만. `IsInSource`). 줄·열은 `Location.GetLineSpan().StartLinePosition`(`#line`으로 옮기지 않은 값)에 1을 더한 것, 파일 경로는 `Location.SourceTree.FilePath`, `text`는 그 줄의 글을 앞뒤 공백을 떼어낸 것이다(`column`은 떼기 전 줄의 열).
- 같은 파일(경로를 `OrdinalIgnoreCase`로 같다고 본다)·줄·열은 하나로 센다(`R02-R14`). 이 거름은 위치를 이유로 가르고 세기 전에 한다(`FindReferencesAsync`는 대상 프레임워크가 둘인 프로젝트에서 같은 위치를 거듭 준다. 2026-12-11 직접 실행: 같은 쓰는 곳 3곳이 10건으로, 대소문자만 다른 경로로 같은 파일을 가져오는 솔루션에서는 같은 위치가 두 경로로 나옴). 대소문자만 다른 경로 가운데 어느 글자를 응답 `path`에 쓰는지는 정하지 않는다(`R02` "범위 밖").
- 위치 가르기: `CodeLocationClassifier`가 소스 위치를 `생성 파일 위치`(그 위치의 문서가 `SourceGeneratedDocument`이거나, 파일 경로가 어느 프로젝트 폴더 바로 아래 `bin`·`obj` 폴더 아래), `루트 밖 위치`(생성 파일 위치가 아니고 파일 경로가 루트 폴더 아래가 아님), 그 밖(결과에 넣음)으로 가른다. 파일 이름 규칙은 쓰지 않는다. 폴더 아래인지는 `OrdinalIgnoreCase`다. 먼저 생성 파일 위치를 가르므로 루트 밖 프로젝트의 `obj` 아래는 `generated`로 센다(`R02-A45`). `excluded`는 `{ "outsideRoot", "generated", "metadata" }`이고 이 Tool에서 `metadata`는 항상 0이다.
- 결과 순서: `path`를 `StringComparer.Ordinal`로, 같은 `path` 안에서는 줄, 그다음 열의 오름차순. `files`는 `path`별로 묶고 항목마다 `{ "path", "references": [ {line, column, text} ] }`다. 응답 `path`는 `Path.GetRelativePath(루트 폴더, FilePath)`에 `\`를 `/`로 바꾼 것이다(루트 폴더를 뗀 나머지는 `FilePath`의 글자 그대로다).
- `limit`: 없으면 25, 1보다 작으면 1, 100보다 크면 100. `total`은 결과에 넣을 수 있는 쓰는 곳(뺀 위치와 거듭 나온 것을 뺀) 전체 수다. 앞에서부터 `limit`개를 후보로 하고, 후보 `k`개로 만든 최종 응답(`total`, `truncated`, `files`, `excluded`, 있으면 `warnings`를 모두 넣은 JSON 문자열의 `Length`)이 50,000 이하인 가장 큰 `k`를 쓴다(후보를 뒤에서부터 줄여 가며 길이를 다시 잰다). `truncated`는 그 `k`가 `total`보다 작으면 true다. 키 순서는 `total`, `truncated`, `files`, `excluded`, `warnings`다. `warnings`는 넣을 문자열이 없으면 키를 넣지 않는다.
- 응답은 `JsonObject`·`JsonArray`를 `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`을 쓰는 `JsonSerializerOptions`로 `ToJsonString`한 문자열이다(`CodeAnalysisTools`와 같다). 응답 글자 수 상한 50,000, `limit` 기본·범위는 상수 한 곳에 둔다.

확인: 단계 9의 찾기·제외·위치 시험이 통과

### 단계 6: `code_semantic_list_roots` (`C02-I4`, `R02-R23`)

- 등록 루트마다 `{ "name", "description" }`만 담은 배열을 돌려준다. `description`이 없으면 JSON null이다. `SolutionPath`·`Configuration`은 어떤 필드에도 넣지 않는다. 작업 공간을 열지 않는다(캐시를 부르지 않는다). 메서드는 `string ListRoots()`다.

확인: 단계 9의 `R02-A29` 시험이 통과

### 단계 7: Tool 이름·힌트·설명 (`R02-R1` 일부)

- 두 Tool 모두 `[McpServerTool(Name = "...", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]`다(`C02-I2`, `C02-I4`). `[Description]`은 한국어로 Tool이 하는 일과 응답 모양을 적는다. `code_find_references` 설명에는 `column`과 `name` 가운데 정확히 하나를 줘야 한다는 것, `limit` 범위, 잘렸을 때 `truncated`가 true라는 것, 처음 부르면 작업 공간을 여는 데 몇 초 걸릴 수 있다는 것을 적는다. 매개변수마다 `[Description]`을 단다. 세 Tool이 모두 갖춰진 등록의 힌트는 `T02_02`가 `R02-A1`로 본다.

확인: 단계 9에서 두 Tool을 직접 호출하는 시험이 통과(힌트 확인은 `T02_02`)

### 단계 8: 공통 시험 틀

- 시험 도우미(`CodeSemanticTestSupport`): 시험마다 임시 작업 폴더 `Path.GetTempPath()` 아래 GUID 폴더(`Base`)를 만들고 그 안 `Root` 폴더가 루트 폴더다. 파일 쓰기는 BOM 없는 UTF-8이고 줄 끝은 `\n`이다. `Touch(상대 경로, 글)`은 글을 쓰고 마지막 쓴 시각을 이전 값(없으면 지금)보다 2초 뒤로 정한다(같은 시각으로 겹쳐 바뀐 것을 못 알아채는 일을 막는다). `Restore(상대 경로)`는 `dotnet restore <절대 경로> --disable-build-servers`를 `Process`(`ArgumentList`, 표준 출력·오류 수집, 120초 제한)로 돌려 종료 코드 0을 요구한다(시험 호스트 안에서 이 방식이 종료 코드 0으로 끝나는 것을 2026-12-11 확인했다). 끝나면 폴더를 지운다(읽기 전용 속성은 풀고 지운다).
- 서버 만들기: `new ServiceCollection().AddMcpServer().WithCodeSemanticTools(루트들)`로 서비스를 만들고 `BuildServiceProvider()`한 공급자에서 `new CodeSemanticTools(공급자)`와 `CodeWorkspaceCache`를 얻는다. 시험이 끝나면 공급자를 `Dispose`한다(열린 작업 공간과 BuildHost 프로세스를 닫는다).
- 응답 읽기: `JsonNode.Parse`. 위치 찾기 도우미 `Locate(상대 경로, 표지 글, 몇 번째, 표지 안 오프셋)`은 파일 글에서 표지의 줄·열(1부터)을 돌려준다.
- 시험 입력은 모두 시험 코드 안의 문자열로 만들어 임시 폴더의 파일로 쓴다. `.cs` 파일을 저장소에 두지 않는다. 대소문자만 다른 경로 시험(`R02-A57`)은 `OperatingSystem.IsWindows()`가 아니면 `Assert.Inconclusive`다.

확인: 아래 단계 9가 통과

### 단계 9: 시험 (`R02-A2`, `R02-A5`~`R02-A23`, `R02-A29`~`R02-A36`, `R02-A39`~`R02-A47`, `R02-A49`~`R02-A55`, `R02-A57`)

- 아래 검증 방법의 표대로 시험 클래스·메서드를 만든다. 시험은 메서드 단위로 병렬 실행된다(`MSTestSettings.cs`). 시험마다 자기 임시 폴더와 서비스 공급자를 쓰므로 서로 겹치지 않는다.

확인: 절차 U가 실패 0

### 단계 10: 검증과 문서 맞춤

- 검증 방법 표대로 확인하고 `V02_01_등록_작업_공간_참조_찾기_Tool_구현.html`에 적는다. 통과한 기준의 "최신 검증", 요구사항·계약 항목 상태, 스펙 "지금 동작"·"파일", 계약·결정의 "코드" 칸, 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절). 이 태스크가 끝난 시점에 `R02-R1`·`R02-R3`·`R02-R19`~`R02-R22`·`R02-R31`은 `T02_02` 몫이라 아직 승인 상태로 남는다. 수용 기준이 두 Tool을 모두 다루는 `R02-A5`·`R02-A13`·`R02-A14`·`R02-A32`·`R02-A40`의 최신 검증과 그 기준이 대상인 `R02-R4`·`R02-R11`·`R02-R12`·`R02-R25`의 상태는 `T02_02`에서 심볼 정보 쪽까지 확인한 뒤 바꾼다. `V02_01`에서 이 다섯 기준은 찾기 쪽 결과를 근거에 적고 판정은 `미확인(심볼 정보 쪽은 T02_02)`으로 둔다.
- 보고서의 "정해야 할 것"에 위험 2번의 항목별로 구현이 고른 동작을 적고, 보고서의 검증 경로는 "단위 테스트(실제 MCP 호출 아님)"로 적는다.

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

1. **문서 글을 열 때 고정하지 않으면 `R02-R10`·`R02-A12`가 깨진다.** Roslyn은 문서 글을 처음 읽을 때 디스크를 읽는다. 열기 뒤 아직 읽지 않은 문서가 바뀌면 그 호출이 `R02-R8`을 거치지 않고 바뀐 글을 본다. 단계 3의 "열기가 끝나면 문서 글을 고정한다"가 이를 막는다. 비용은 열 때 모든 문서를 읽는 것이다(이 태스크에서 시간은 재지 않았다). 수정 시각을 읽기 전에 기억하므로, 기억한 뒤 읽기 전에 바뀐 파일은 다음 호출에서 한 번 더 갈아 끼워질 뿐이다.
2. **문서가 정하지 않아 구현이 고르는 동작.** 이 태스크는 정하지 않고 시험도 하지 않는다(시험 입력에 넣지 않는다). 구현은 한쪽을 고르고 무엇을 골랐는지 보고서의 "정해야 할 것"에 적어 사용자가 보게 한다.
   - 문서의 줄 수가 끝 줄바꿈 뒤의 빈 줄을 세는지(단계 4의 4번). 시험의 줄 범위 입력은 끝 줄바꿈이 없는 3줄 파일만 쓴다(`T02_02`의 `R02-A28`).
   - 문서 파일을 읽다가 실패할 때(다른 프로그램이 잠금, 읽는 사이에 지워짐)의 `R02-R8` 동작.
   - 열기 중에 바뀐 프로젝트 파일·`obj/project.assets.json`: 감시 파일의 수정 시각을 열기가 끝난 직후에 기억하므로, 열기 중에 바뀐 파일은 다시 열기 계기가 되지 않을 수 있다.
   - `warnings`만으로(`files`가 빈 채로) 응답이 50,000자를 넘을 때. `R02-R18`을 글자 그대로 따르면 `files`가 비고 `truncated`가 true가 된다. 이 입력은 수용 기준에 없다.
   - 대소문자만 다른 경로로 같은 파일을 가져올 때 응답 `path`가 어느 글자인가(`R02` "범위 밖": 보장하지 않음).
   - 복원되지 않은 프로젝트가 대상 프레임워크 여럿인 프로젝트일 때 한 문장으로 세는 규칙(`C02` 공통)은 수용 기준이 없어 시험하지 않는다.
   - `name`으로 위치를 정할 때 문서 주석 안의 식별자 토큰(`cref`·`paramref` 값 등)을 후보로 보는지(`C02`가 정하지 않았다). 기본 `DescendantTokens(span)`은 보지 않고 `descendIntoTrivia: true`는 본다(2026-12-11 직접 실행: `Lib/Api.cs` 10줄 `name=Api`, 9줄 `name=value`). 시험은 이 경우를 넣지 않는다.
3. **열기 취소의 경합.** 마지막 기다리던 호출이 취소돼 열기가 취소 요청을 받았지만 아직 끝나지 않은 때 새 호출이 오면 새 열기를 시작해야 한다(단계 3의 1번). 이 경합은 수용 기준이 없어 시험하지 않는다. 시험 `R02-A42`는 취소가 열기 도중에 도착하도록 `OpenGate`로 열기 시작을 알아챈 직후 취소하고, 취소된 열기가 끝나기를 `OpenEndCount`로 기다린 뒤 상태를 본다. 실제 열기는 이 PC에서 1.6~2.0초 걸렸다(2026-12-11 직접 실행 4회, 프로젝트 1~2개). 열기가 취소보다 먼저 끝나는 느린 읽기 환경이 아니면 안정적이다.
4. **열린 작업 공간을 닫는 시점.** 다시 열기가 끝나 옛 작업 공간을 바꿀 때 그것을 쥔 호출이 있으면 그 호출이 끝난 뒤 닫아야 한다(단계 3 끝). 수용 기준이 없어 시험하지 않는다.
5. **복원에 필요한 환경.** `Restore`는 `dotnet restore`를 실행하므로 이 PC에서는 .NET SDK 11.0.100과 대상 프레임워크 `net10.0` 참조 팩(`Microsoft.NETCore.App.Ref` 10.0.15, SDK 동봉)만으로 패키지를 안 쓰는 프로젝트가 복원된다(2026-12-11 직접 실행). 패키지를 쓰는 입력(`R02-A32`·`R02-A33`의 `Humanizer.Core` 2.14.1)은 전역 패키지 폴더에 그 패키지가 있거나 nuget.org에 닿아야 한다. `R02-A18`의 `net8.0;net10.0` 프로젝트는 `net8.0` 참조 팩(8.0.34, 이 SDK 동봉)으로 복원됐다.
6. **소스 생성기 개수는 SDK에 따른다.** `R02-A19`의 `System.Text.Json` 소스 생성기 문서 위치 수(이 SDK에서 23)는 SDK 버전에 따라 다르다. 시험은 그 수를 시험 안에서 독립으로 세어 견주고 1 이상임만 요구한다.
7. **시험 시간.** 시험마다 `dotnet restore`(1~2초)와 열기(약 1.7초)를 한다. 구현 뒤 `CodeSemantic` 시험 전체 시간을 재서 보고서에 적는다(이 태스크에서 재지 않았다).
8. **호출마다 디스크를 훑는다.** `R02-R24`의 .cs 목록 확인이 호출마다 프로젝트 폴더를 나열한다. 큰 솔루션에서의 시간은 재지 않았다(스펙 "전제"의 열기 8.9~11.9초 솔루션은 .cs 249개).
9. **검증 경로는 단위 테스트이고 실제 MCP 호출이 아니다.** 수용 기준의 "호출"은 시험 안에서 `CodeSemanticTools`의 메서드를 부르는 것이다. 보고서에 "검증 경로: 단위 테스트(실제 MCP 호출 아님)"로 적는다.

## 검증 방법

### 절차

- 절차 B: 저장소 루트에서 `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`. 기준 결과는 경고 0·오류 0이다(2026-12-11 복사본에 두 패키지 참조를 더한 상태에서 실행).
- 절차 P: `dotnet list src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj package --include-transitive --vulnerable`와 같은 명령의 `--deprecated`. 복사본(두 패키지 추가)에서 둘 다 "없습니다"가 나왔다(2026-12-11 실행).
- 절차 H: 절차 B 뒤 `src/Biz.Bizadm.MCP.ToolKit/bin/Debug/net10.0`과 `tests/Biz.Bizadm.MCP.ToolKit.Tests/bin/Debug/net10.0` 두 폴더에 `BuildHost-net472`와 `BuildHost-netcore` 폴더가 있다(2026-12-11 복사본에서 확인).
- 절차 U: `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj --filter "FullyQualifiedName~Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic"`. 두 패키지 참조를 더한 복사본의 전체 시험(`--filter` 없음)은 `통과 1011, 건너뜀 12, 실패 0`이다(2026-12-11 실행). 구현 뒤 전체 시험도 한 번 돌려 실패 0인지 본다.

### 공통 시험 입력

시험 입력은 아래 "파일 묶음"(FX-\*)이다. `Root`는 루트 폴더, `Base`는 그 바깥이다. 파일 내용 블록의 줄 번호는 보이려고 붙인 것이 아니라 줄 번호를 말로 적은 것이다(파일에는 넣지 않는다). 각 묶음의 "복원"에 적은 대상을 `Restore`한 뒤 쓴다. 프로젝트 파일 `Csproj(…)`는 다음 모양이다(`<TargetFramework>net10.0</TargetFramework>`와 `<Nullable>enable</Nullable>`가 든 `Microsoft.NET.Sdk` 프로젝트이고, 아래에 적은 `ItemGroup`·속성이 더해진다).

```
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

- **FX-A** (복원: `Root/Basic.slnx`, `Root/Extra/Extra.csproj`). `Root/Basic.slnx`는 `Lib/Lib.csproj`와 `App/App.csproj` 프로젝트 둘을 가진다(`<Solution>` 아래 `<Project Path="..."/>`). `Extra`는 솔루션에 없다.
  - `Root/Lib/Lib.csproj`: `Csproj()`. `Root/App/App.csproj`, `Root/Extra/Extra.csproj`: `Csproj()` + `<ProjectReference Include="..\Lib\Lib.csproj" />`
  - `Root/Lib/Api.cs`(줄 1~22, 마지막 줄 뒤에 `\n`):

```
namespace Fx.Lib;

/// <summary>
/// Entry points.
/// </summary>
public static class Api
{
    /// <summary>
    /// Returns <paramref name="value"/>   as is
    /// for <see cref="Api"/>.
    /// </summary>
    public static int Target(int value) => value;

    public static int Target(string value) => value.Length;

    public static int Unused() => 0;
}

public class Other
{
    public int Target(int value) => value;
}
```

  - `Root/Lib/Use.cs`(줄 14가 `Trimmed`):

```
namespace Fx.Lib;

public static class Use
{
    public static int Run()
    {
        int first = Api.Target(1) + Api.Target(2);
        int second = Api.Target(3);
        int text = Api.Target("x");
        int other = new Other().Target(4);
        return first + second + text + other;
    }

    public static string Trimmed(string s) => s.Trim();
}
```

  - `Root/App/Caller.cs`: `namespace Fx.App;` 빈 줄 `public static class Caller` `{` `    public static int Call() => Fx.Lib.Api.Target(5);` `}`(줄 5가 `Call`)
  - `Root/Extra/Late.cs`: `namespace Fx.Extra;` 빈 줄 `public static class Late` `{` `    public static int Call() => Fx.Lib.Api.Target(6);` `}`
  - `Root/Lib/Three.cs`: `class A`, `{`, `}`를 줄 끝 `\n`으로 잇고 마지막 줄 뒤에 줄바꿈이 없다(정확히 3줄, `T02_02`가 줄 범위·열 범위·위치의 심볼 null 시험에 쓴다)
  - **R-A**(`Target(int)`를 `Lib/Api.cs` 12줄 23열 또는 `Lib/Use.cs` 7줄 25열로 부른 결과): `total` 4, `truncated` false, `files`는 `App/Caller.cs`(`{5, 44, "public static int Call() => Fx.Lib.Api.Target(5);"}`)와 `Lib/Use.cs`(`{7, 25, "int first = Api.Target(1) + Api.Target(2);"}`, `{7, 41, 같은 글}`, `{8, 26, "int second = Api.Target(3);"}`) 순서, `excluded`는 셋 다 0, `warnings` 키 없음.
- **FX-Cfg** (복원: `Root/Cfg.slnx`). `Cfg.slnx`는 `P/P.csproj` 하나. `P.csproj`: `Csproj()`. `Root/P/Cfg.cs`(줄 5가 `Hit` 선언 `    public static void Hit() { }`, 9줄 `#if DEBUG`, 10줄 `        Hit(); // debug-one`, 11줄 `        Hit(); // debug-two`, 12줄 `#else`, 13줄 `        Hit(); // release-one`, 14줄 `#endif`):

```
namespace Fx.Cfg;

public static class Cfg
{
    public static void Hit() { }

    public static void Run()
    {
#if DEBUG
        Hit(); // debug-one
        Hit(); // debug-two
#else
        Hit(); // release-one
#endif
    }
}
```

  `Hit`는 5줄 24열.
- **FX-Def** (복원: `Root/Def.slnx`). `Def.slnx`는 `P/P.csproj` 하나, `P.csproj`는 `Csproj()`. `Root/P/Def.cs`(`Hit`는 5줄 24열):

```
namespace Fx.Def;

public static class Def
{
    public static void Hit() { }

    public static void Run()
    {
        Hit(); // always
#if EXTRA
        Hit(); // extra
#endif
    }
}
```

  프로젝트 파일에 전처리 기호를 더한 모양은 `Csproj()`의 `PropertyGroup`에 `<DefineConstants>$(DefineConstants);EXTRA</DefineConstants>`를 더한 것이다(복원 없이 바꿔도 다시 열면 반영된다. 2026-12-11 직접 실행: 쓰는 곳 1건→2건).
- **FX-Broken** (복원: `Root/Lib/Lib.csproj`만). `Root/Broken.slnx`는 `Lib/Lib.csproj`와 `Bad/Bad.csproj`. `Lib.csproj`: `Csproj()`. `Root/Lib/Api.cs`: `namespace Fx.Lib;` 빈 줄 `public static class Api` `{` `    public static int Target(int value) => value;`(5줄) `}` 빈 줄 `public static class Use` `{` `    public static int Run() => Api.Target(1);`(10줄) `}`. `Root/Bad/Bad.csproj`(닫히지 않은 요소):

```
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0
</Project>
```

  `Root/Bad/Bad.cs`: `namespace Fx.Bad;` 빈 줄 `public static class Bad` `{` `}`. 이 입력으로 `OpenSolutionAsync`가 `Failure` 진단 1건(프로젝트 파일을 읽지 못함)을 내고 `Lib`는 정상으로 열린다(2026-12-11 직접 실행). `Bad`는 `Projects`에 문서 0개로 남아 복원되지 않은 프로젝트(폴더에 `obj/project.assets.json` 없음)로도 센다.
- **FX-Restore** (처음에는 복원하지 않는다). `Root/Nr.slnx`는 `Nr/Nr.csproj` 하나. `Nr.csproj`는 `Csproj()` + `<ItemGroup><PackageReference Include="Humanizer.Core" Version="2.14.1" /></ItemGroup>`. `Root/Nr/Use.cs`(7줄 `    public static string Make() => "HelloWorld".Humanize();`, 9줄 `    public static string Again() => Make();`):

```
using Humanizer;

namespace Fx.Nr;

public static class Local
{
    public static string Make() => "HelloWorld".Humanize();

    public static string Again() => Make();
}
```

  복원 전에는 `Humanize`의 위치의 심볼이 null이고 복원 뒤에는 `string.Humanize()`(외부 DLL 심볼, 쓰는 곳 1건)다(2026-12-11 직접 실행). `Make`(7줄 `Make` 선언 위치)의 쓰는 곳은 복원 전후 모두 `Use.cs` 9줄 1건이다.
- **FX-Multi** (복원: `Root/Multi.slnx`). `Multi.slnx`는 `Mt/Mt.csproj` 하나. `Mt.csproj`는 `Csproj()`에서 `<TargetFramework>`를 `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>`로 바꾼 것. 열면 프로젝트 둘 `Mt(net10.0)`, `Mt(net8.0)`이 되고 문서 순서는 `Mt(net10.0)`이 먼저다(문자 코드 순, 2026-12-11 직접 실행). `Root/Mt/Over.cs`(24줄):

```
namespace Fx.Mt;

public static class A
{
#if NET10_0_OR_GREATER
    public static void Foo(int value) { }
#endif
    public static void Foo(long value) { }
#if !NET10_0_OR_GREATER
    public static void Qux(int value) { }
#endif
    public static void Qux(long value) { }
    public static void Plain() { }
}

public static class U
{
    public static void Twice() { A.Plain(); A.Plain(); }
#if !NET10_0_OR_GREATER
    public static void OldOnly() { A.Plain(); }
#endif
    public static void FooCalls() { A.Foo(1); A.Foo(1L); }
    public static void QuxCalls() { A.Qux(1); A.Qux(1L); }
}
```

  `Plain` 선언은 13줄 24열, `Plain` 쓰는 곳은 18줄 36열·18줄 47열·20줄 38열(2026-12-11 직접 실행: 거듭 나온 10건을 같은 위치끼리 합치면 이 3곳). 22줄(`FooCalls`)의 `Foo` 후보 열은 39, 49이고 `Mt(net10.0)` 문서에서는 `Foo(int)`와 `Foo(long)`(서로 다른 심볼), `Mt(net8.0)` 문서에서는 둘 다 `Foo(long)`이다. 23줄 `Qux` 후보 열은 39, 49이고 `Mt(net10.0)` 문서에서는 둘 다 `Qux(long)`, `Mt(net8.0)` 문서에서는 `Qux(int)`와 `Qux(long)`이다. 20줄 `OldOnly` 줄은 `Mt(net10.0)` 문서에서는 꺼진 구간(토큰 없음)이고 `Mt(net8.0)` 문서에서는 `Plain`이 `Fx.Mt.A.Plain()`이다.
- **FX-Ord** (복원: `Root/Ord.slnx`). `Ord.slnx`는 `O/O.csproj` 하나. `O.csproj`: `Csproj()`. `Root/O/Api.cs`: `namespace Fx.Ord;` 빈 줄 `public static class Api` `{` `    public static void Mark() { }`(5줄) `}`. 파일 `Root/O/B.cs`, `Z.cs`, `_u.cs`, `a.cs`는 각각(`Name`은 `ClsB`, `ClsZ`, `Cls_u`, `Clsa`):

```
namespace Fx.Ord;

public static class Name
{
    public static void Run()
    {
        Api.Mark(); Api.Mark();
        Api.Mark();
    }
}
```

  `Mark`는 `Api.cs` 5줄 24열. 쓰는 곳은 파일마다 7줄 13열, 7줄 25열, 8줄 13열(모두 12건).
- **FX-Bulk** (복원: `Root/Bulk.slnx`). `Bulk.slnx`는 `B/B.csproj` 하나. `Root/B/Api.cs`: FX-Ord의 `Api.cs`와 같되 네임스페이스 `Fx.Bulk`. `Root/B/Bulk.cs`: 1줄 `namespace Fx.Bulk;`, 2줄 빈 줄, 3줄 `public static class Bulk`, 4줄 `{`, 5줄 `    public static void Run()`, 6줄 `    {`, 7~156줄 `        Api.Mark();` 150줄, 157줄 `    }`, 158줄 `}`. `Mark`는 `Api.cs` 5줄 24열. 쓰는 곳은 7~156줄의 13열(150건, 한 파일).
- **FX-Long** (복원: `Root/Long.slnx`). `Long.slnx`는 `L/L.csproj` 하나. `Root/L/Api.cs`: FX-Ord의 `Api.cs`와 같되 `Fx.Long`. `Root/L/Long.cs`: 1줄 `namespace Fx.Long;`, 2줄 빈 줄, 3줄 `public static class Long`, 4줄 `{`, 5줄 `    public static void Run()`, 6줄 `    {`, 7~9줄 `        // header`, 10~99줄 `        Api.Mark(); // ` 다음에 `x` 600개(90줄, 줄마다 글이 같다), 100줄 `    }`, 101줄 `}`. 쓰는 곳은 10~99줄의 13열(90건). 항목 JSON의 길이가 모두 같다(줄 번호가 모두 두 자리).
- **FX-Excl** (복원: `Root/Excl.slnx`). `Base` 아래에 `Root/`, `Other/`, `Outside/`가 나란히 있다. `Root/Excl.slnx`는 `Lib/Lib.csproj`와 `../Other/Other.csproj`. `Root/Lib/Lib.csproj`: `Csproj()` + `<ItemGroup>`에 `<Compile Include="..\..\Outside\PocoOutside.cs" Link="PocoOutside.cs" />`, `<Compile Include="obj\Generated\PocoObj.cs" />`, `<Compile Include="obj\Generated\CtxObj.cs" />`. `Other/Other.csproj`: `Csproj()` + `<ItemGroup>`에 `<ProjectReference Include="..\Root\Lib\Lib.csproj" />`, `<Compile Include="obj\Gen\PocoOtherObj.cs" />`. 파일(각 줄 끝 `\n`, 줄 구분은 아래 줄 단위):
  - `Root/Lib/Models.cs`: `namespace Fx.Excl;` 빈 줄 `public class Poco` `{` `    public int Id { get; set; }` `    public string? Name { get; set; }` `}`(`Poco`는 3줄 14열)
  - `Root/Lib/Ctx.cs`: `using System.Text.Json.Serialization;` 빈 줄 `namespace Fx.Excl;` 빈 줄 `[JsonSerializable(typeof(Poco))]`(5줄, `Poco`는 26열) `public partial class Ctx : JsonSerializerContext`(6줄, `Ctx`는 22열) `{` `}`
  - `Root/Lib/Ctx.Extra.cs`: `namespace Fx.Excl;` 빈 줄 `public partial class Ctx`(3줄, `Ctx`는 22열) `{` `    public static int Marker => 1;` `}`
  - `Root/Lib/Use.cs`: `namespace Fx.Excl;` 빈 줄 `public static class PocoUse` `{` `    public static Poco Make() => new Poco();`(5줄, `Poco` 19열·38열) `}`
  - `Root/Lib/src/bin/Helper.cs`: `PocoUse`와 같되 클래스 이름 `BinHelper`
  - `Root/Lib/obj/Generated/PocoObj.cs`: 같되 클래스 이름 `PocoObj`. `Root/Lib/obj/Generated/CtxObj.cs`: `namespace Fx.Excl;` 빈 줄 `public partial class Ctx` `{` `}`
  - `Outside/PocoOutside.cs`: 같되 클래스 이름 `PocoOutside`, 그 뒤에 빈 줄과 `public partial class Ctx` `{` `}`를 더한다
  - `Other/PocoOther.cs`: `namespace Fx.Other;` 빈 줄 `public static class PocoOther` `{` `    public static Fx.Excl.Poco Make() => new Fx.Excl.Poco();`(5줄, `Poco` 27열·54열) `}`
  - `Other/obj/Gen/PocoOtherObj.cs`: 같되 클래스 이름 `PocoOtherObj`

  `Poco`의 쓰는 곳은 이 SDK에서 36건이다: 일반 문서 13곳(`Lib/Ctx.cs` 1, `Lib/Use.cs` 2, `Lib/src/bin/Helper.cs` 2, `Lib/obj/Generated/PocoObj.cs` 2, `Outside/PocoOutside.cs` 2, `Other/PocoOther.cs` 2, `Other/obj/Gen/PocoOtherObj.cs` 2)와 소스 생성기 문서 23곳(2026-12-11 직접 실행). 기대: `files`는 `Lib/Ctx.cs`, `Lib/Use.cs`, `Lib/src/bin/Helper.cs`, `total` 5, `outsideRoot` 4(`Outside/PocoOutside.cs` 2 + `Other/PocoOther.cs` 2), `generated`는 `4 + S`(`Lib/obj/Generated/PocoObj.cs` 2 + `Other/obj/Gen/PocoOtherObj.cs` 2 + 소스 생성기 문서의 쓰는 곳 수 `S`).
- **FX-Dup** (복원: `Root/Dup.slnx`). Windows 전용. `Dup.slnx`는 `Lib/Lib.csproj`, `C1/C1.csproj`, `C2/C2.csproj`. `Lib.csproj`: `Csproj()`. `C1.csproj`: `Csproj()` + `<ProjectReference Include="..\Lib\Lib.csproj" />`와 `<Compile Include="..\Common\Use.cs" Link="Use.cs" />`. `C2.csproj`는 같되 `Compile Include`가 `..\common\USE.cs`(대소문자만 다름). `Root/Lib/Mark.cs`: `namespace Fx.Dup;` 빈 줄 `public static class Marker` `{` `    public static void Mark() { }`(5줄, `Mark` 24열) 빈 줄 `    public static void Run() { Mark(); }`(7줄) `}`. `Root/Common/Use.cs`: `namespace Fx.DupUse;` 빈 줄 `public static class UseMark` `{` `    public static void Go() { Fx.Dup.Marker.Mark(); }`(5줄) `}`. 두 프로젝트가 같은 파일을 서로 다른 대소문자의 `FilePath`로 가져온다(2026-12-11 직접 실행: 쓰는 곳이 `Common/Use.cs`·`common/USE.cs` 두 경로로 나와 3건). `Mark`의 합친 쓰는 곳은 2건이다: `Lib/Mark.cs` 7줄 32열, 그리고 `Common/Use.cs` 5줄 45열(같은 파일이므로 한 곳).
- **FX-Link** (복원: `Root/Link.slnx`). `Link.slnx`는 `Lib/Lib.csproj` 하나. `Lib.csproj`: `Csproj()` + `<ItemGroup>`에 `<Compile Include="..\Shared\Existing.cs" Link="Existing.cs" />`, `<Compile Include="..\Shared\Late.cs" Link="Late.cs" />`. `Root/Lib/Api.cs`: `namespace Fx.Link;` 빈 줄 `public static class Api` `{` `    public static int Target(int value) => value;`(5줄, `Target` 23열) `}`. `Root/Shared/Existing.cs`: `namespace Fx.Link;` 빈 줄 `public static class Existing` `{` `    public static int Call() => Api.Target(1);` `}`. `Root/Shared/Late.cs`는 처음에 없다. 이후에 쓰는 `Late.cs`: `Existing.cs`와 같되 클래스 이름 `Late`와 `Api.Target(2)`. 파일이 없는 `Compile` 항목은 열기를 실패시키지 않고 문서가 글 0자로 생긴다(2026-12-11 직접 실행). `Shared` 폴더는 프로젝트 폴더(`Root/Lib`) 밖이고 루트 폴더(`Root`) 안이다.
- **FX-Empty**: `Root/Empty.slnx`의 글은 `<Solution>`과 `</Solution>` 두 줄(프로젝트 없음). 열면 프로젝트 0개이고 열기 실패(대상 파일 문서 없음)다. 비교로, 프로젝트 하나가 문서 0개로 열리는 입력은 `GenerateAssemblyInfo`·`GenerateTargetFrameworkAttribute`·`EnableDefaultCompileItems`를 모두 끈 프로젝트뿐이다(기본 설정의 빈 프로젝트는 `obj` 아래 `AssemblyInfo.cs` 문서가 생겨 열기 실패가 아니다. 2026-12-11 직접 실행).
- **FX-Missing**: 루트의 `SolutionPath`가 `Root/Nope.slnx`인데 그 파일이 없다. 열기는 `FileNotFoundException`으로 끝난다(2026-12-11 직접 실행).
- **FX-At** (복원: `Root/At.slnx`). `At.slnx`는 `Lib/Lib.csproj` 하나, `Lib.csproj`는 `Csproj()`. `Root/Lib/Api.cs`: `namespace Fx.Lib;` 빈 줄 `public static class Api` `{` `    public static int Target(int value) => value;` `}`. `Root/Lib/At.cs`:

```
namespace Fx.Lib;

public static class At
{
    public static int Run()
    {
        int @class = 1;
        return @class + 1;
    }

    public static int Mixed() => Nope.Target() + Api.Target(8);
}
```

  8줄의 `@class`는 16열 시작이고 `FindSymbolAtPosition`이 지역 변수 `@class`를 준다(쓰는 곳 1건). 11줄 `Target` 후보 열은 39(앞의 `Nope.Target`, 심볼 null)와 54(`Api.Target(int)`)다(2026-12-11 직접 실행).

### 검증 방법 표

시험 클래스는 모두 네임스페이스 `Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic`에 있다. 종류는 모두 단위 테스트이고 실행은 절차 U다. `Tool`은 해당 묶음의 루트를 등록한 `CodeSemanticTools`, `Cache`는 같은 공급자의 `CodeWorkspaceCache`, "find"는 `FindReferences`다. 호출의 `root`는 묶음에 맞춰 시험이 등록한 이름이다(`main` = FX-A). "위치로 부른다"는 `Locate`로 구한 줄·열을 `column`으로 주는 것이다. "같다"는 `JsonNode.DeepEquals`다. 파일을 바꾸는 시험은 `Touch`를 쓴다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R02-A2` | 단위 테스트 | `CodeSemanticRegistrationTests#WithCodeSemanticTools_InvalidOptions_Throws`(`[DataRow]`), `#WithCodeSemanticTools_NullArguments_Throw`, `#WithCodeSemanticTools_ValidOptions_DoNotThrow` | 기준 루트 `Name=a`, `SolutionPath=Path.Combine(Path.GetTempPath(), "x.slnx")`(파일 없음) | 기준 루트에서 한 값만 바꿔 등록한다. 오류 행: `Roots`가 null, 빈 목록, null 항목이 든 목록, `Name` null·`""`, 같은 이름 `a`와 `A` 둘, `SolutionPath` null·`""`·`"relative/x.slnx"`·`Path.Combine(Path.GetTempPath(), "x.txt")`·`Path.Combine(Path.GetTempPath(), "x")`. 그리고 `builder` null, `configure` null. 정상 행: 확장자가 `.sln`, `.csproj`, `.SLNX`인 경로(파일 없음) | 오류 행은 `ArgumentException`(정확히 그 형식), `builder`·`configure` null은 `ArgumentNullException`이며 모두 등록 때 던져진다. 정상 행은 예외가 없다 |
| `R02-A5` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#FirstCall_OpensWorkspace_NotBefore` | FX-A, 루트 `main` 하나 | 등록 직후 `Cache.OpenCount("main")`, `Cache.IsLoaded("main")` → find(R-A의 호출) | 호출 전 `OpenCount` 0, `IsLoaded` false. 호출 뒤 `OpenCount` 1, `IsLoaded` true, 응답이 R-A와 같다 |
| `R02-A6` | 단위 테스트 | `CodeFindReferencesTests#Find_ConfigurationSelectsIfRegion`(`[DataRow]`) | FX-Cfg, 루트마다 `Configuration` 값만 다르다 | `Configuration`이 `"Release"`인 루트로 `Hit` 선언(5줄 24열)을 find. 같은 행에서 `"Foo"`, `""`, null | `"Release"`: `total` 1, `Cfg.cs`의 쓰는 곳은 13줄 9열(`Hit(); // release-one`)뿐이고 10·11줄은 없다. `"Foo"`도 같은 결과이고 오류가 없다(이름이 있는 구성인지 보지 않는다. 2026-12-11 직접 실행). `""`와 null은 `R02-A39`의 결과와 같다 |
| `R02-A7` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#UnchangedFiles_NoReopen` | FX-A, `main` | R-A 호출을 세 번 | 세 응답이 R-A와 같고 `OpenCount("main")`이 1이다 |
| `R02-A8` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#OverlappingCalls_OpenOnce` | FX-A, `main`. `Cache.OpenGate`를 열기가 시작하면 `TaskCompletionSource`를 기다리는 함수로 정한다 | R-A 호출 셋을 동시에 시작(`Task`를 만들고 기다리지 않음) → `Cache.WaiterCount("main")`이 3이 될 때까지(30초 제한) 기다림 → `TaskCompletionSource`를 푼다 → 셋을 기다림 | 셋 모두 R-A와 같은 응답. `OpenCount("main")` 1 |
| `R02-A9` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#EditedDocument_IsReflectedWithoutReopen` | FX-A, `main` | find(R-A) → `Lib/Use.cs`의 `int other = new Other().Target(4);` 줄 뒤에 줄 `        int added = Api.Target(7);`를 더해 `Touch` → find(R-A의 호출) | 두 번째 응답의 `total` 5이고 `Lib/Use.cs`의 쓰는 곳 가운데 `text`가 `int added = Api.Target(7);`인 것이 하나 더 있다. `OpenCount("main")` 1 |
| `R02-A10` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#ProjectFileDefineConstant_ReopensAndEnablesRegion` | FX-Def, 루트 `def` | `Hit` 선언(5줄 24열)을 find → `P/P.csproj`를 `DefineConstants`에 `EXTRA`를 더한 글로 `Touch` → find | 첫 응답 `total` 1(9줄), 둘째 응답 `total` 2(9줄, 11줄). `OpenCount("def")` 2 |
| `R02-A11` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#SolutionFileAddsProject_ReopensAndFindsIt` | FX-A, `main` | find(R-A) → `Basic.slnx`를 `Extra/Extra.csproj` 프로젝트를 더한 글로 `Touch` → find | 둘째 응답의 `total` 5이고 `files`가 `App/Caller.cs`, `Extra/Late.cs`(`{5, 44, "public static int Call() => Fx.Lib.Api.Target(6);"}`), `Lib/Use.cs` 순이다. `OpenCount("main")` 2 |
| `R02-A12` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#DocumentChangedAfterSnapshot_ResultFollowsSnapshot` | FX-A, `main` | find(R-A)로 연다 → `Lib/Use.cs`에 `int added = Api.Target(7);` 줄을 더해 `Touch` → `snapshot = Cache.GetSnapshotAsync("main")` → `Lib/Use.cs`의 `int added` 줄 뒤에 줄 `        int again = Api.Target(8);`을 더하고 `App/Caller.cs`의 `Call` 줄 뒤에 줄 `    public static int Another() => Fx.Lib.Api.Target(9);`를 더해 둘 다 `Touch` → `CodeReferenceSearch`(스냅숏으로 응답을 만드는 내부 진입점)를 그 스냅숏으로 R-A의 입력으로 부름 | 응답의 `total` 5이고 `text`가 `int added = Api.Target(7);`인 쓰는 곳이 있으며 `Target(8)`·`Target(9)`가 든 쓰는 곳은 없다(`App/Caller.cs`는 1곳 그대로). 이어 find(R-A의 호출)을 새로 부르면 `total` 7이고 `Target(8)`·`Target(9)`가 든 쓰는 곳이 있다 |
| `R02-A13` | 단위 테스트 | `CodeFindReferencesTests#Find_ProjectLoadFailure_ReturnsOthersAndWarnings` | FX-Broken, 루트 `broken`. 기대 진단 메시지는 시험 안에서 같은 솔루션을 `MSBuildWorkspace.Create()`로 따로 열어 `RegisterWorkspaceFailedHandler`로 모은 `Kind`가 `Failure`인 `Message`들이다 | `Api.Target`을 `Lib/Api.cs` 5줄 23열로 find | `total` 1이고 `Lib/Api.cs`의 10줄이 있다. `warnings`에 기대 메시지마다 같은 문자열이 정확히 하나 있고, `Bad/Bad.csproj`의 절대 경로를 담은 문자열이 하나 더 있다(복원되지 않은 프로젝트). `warnings` 항목 수는 기대 메시지 수 + 1이다 |
| `R02-A14` | 단위 테스트 | `CodeFindReferencesTests#Find_OpenFailure_ThrowsWithRootName`(`[DataRow]`) | 루트 `missing`(FX-Missing), 루트 `empty`(FX-Empty). 기대 예외 메시지는 시험 안에서 `MSBuildWorkspace.Create().OpenSolutionAsync(그 경로)`가 던지는 예외의 `Message`다 | find(`root=missing`, `path=Lib/Api.cs`, `line=1`, `column=1`), find(`root=empty`, 같은 입력) | 둘 다 `McpException`(정확히 그 형식)이고 메시지에 루트 이름(`missing`·`empty`)이 있다. `missing`의 메시지에는 기대 예외 메시지가 그대로 들어 있다 |
| `R02-A15` | 단위 테스트 | `CodeFindReferencesTests#Find_SameNameOverloadsAndOtherTypes_AreNotMixed` | FX-A, `main` | `Target(int)`(12줄 23열)을 find(R-A). `Target(string)`(14줄 23열)을 find. `Other.Target`(`Lib/Api.cs` 21줄 `    public int Target(int value) => value;`의 `Target` 위치)을 find | R-A와 같다(`Target("x")`·`new Other().Target(4)` 줄 없음). `Target(string)`은 `total` 1이고 `Lib/Use.cs` 9줄의 한 곳. `Other.Target`은 `total` 1이고 `Lib/Use.cs` 10줄의 한 곳 |
| `R02-A16` | 단위 테스트 | `CodeFindReferencesTests#Find_ReferencingProject_IsIncluded` | FX-A, `main` | R-A의 호출 | 응답 `files`에 `App/Caller.cs`가 있고 그 항목이 `{5, 44}`다 |
| `R02-A17` | 단위 테스트 | `CodeFindReferencesTests#Find_FromDeclarationAndFromUsage_AreEqual` | FX-A, `main` | `Target(int)`을 선언 위치(12줄 23열)와 쓰는 곳 위치(`Lib/Use.cs` 7줄 25열)로 find | 두 응답이 같다(R-A) |
| `R02-A18` | 단위 테스트 | `CodeFindReferencesTests#Find_MultiTargetProject_ReportsEachReferenceOnce` | FX-Multi, 루트 `multi` | `Plain` 선언(`Mt/Over.cs` 13줄 24열)을 find | `total` 3, `files`는 `Mt/Over.cs` 하나이고 쓰는 곳이 `{18,36}`, `{18,47}`, `{20,38}`이다(거듭 나온 것 없음) |
| `R02-A19` | 단위 테스트 | `CodeFindReferencesExclusionTests#Find_ExcludesOutsideRootGeneratedAndBinObj` | FX-Excl, 루트 `excl`. `S`는 시험 안에서 같은 솔루션을 `MSBuildWorkspace`로 따로 열어 `Poco`의 `FindReferencesAsync` 위치 가운데 `ReferenceLocation.Document`가 `SourceGeneratedDocument`인 것의 수로 센다 | `Poco` 선언(`Lib/Models.cs` 3줄 14열)을 find(`limit=100`) | `files`의 경로 목록이 정확히 `Lib/Ctx.cs`, `Lib/Use.cs`, `Lib/src/bin/Helper.cs`이고 `total` 5. `excluded.outsideRoot` 4, `excluded.generated`는 `4 + S`, `excluded.metadata` 0. `S`는 1 이상이다 |
| `R02-A20` | 단위 테스트 | `CodeFindReferencesTests#Find_NoReferences_ReturnsZeroTotal` | FX-A, `main` | `Unused`(`Lib/Api.cs` 16줄의 `Unused` 위치)를 find | 오류 없이 `{"total":0,"truncated":false,"files":[],"excluded":{"outsideRoot":0,"generated":0,"metadata":0}}`와 같다 |
| `R02-A21` | 단위 테스트 | `CodeFindReferencesTests#Find_LimitAndTruncated`(`[DataRow]`) | FX-Bulk 루트 `bulk`와 FX-A `main` | `bulk`: `Mark` 선언을 `limit`=10 / 150 / 100으로 find. `main`: R-A의 호출을 `limit`=3 / 4 / 10으로 | `bulk` 10: `Bulk.cs`의 쓰는 곳 10개가 7~16줄, `total` 150, `truncated` true. `bulk` 150: 100개(7~106줄), `total` 150, `truncated` true. `bulk` 100: 같은 100개. `main` 3: `App/Caller.cs`의 1개와 `Lib/Use.cs`의 `{7,25}`, `{7,41}`(결과 순서의 앞 3개), `total` 4, `truncated` true. 4와 10: 4개, `total` 4, `truncated` false |
| `R02-A22` | 단위 테스트 | `CodeFindReferencesTests#Find_LimitIsClamped`(`[DataRow]`) | FX-Bulk, `bulk` | `Mark` 선언을 `limit` 생략, 0, -5, 1, 100, 101, 1000으로 find | 넣은 쓰는 곳 수가 차례로 25, 1, 1, 1, 100, 100, 100이고 `total`은 늘 150, `truncated`는 늘 true |
| `R02-A23` | 단위 테스트 | `CodeFindReferencesTests#Find_ResponseOver50000Chars_TruncatesAtLimit` | FX-Long, `long` | `Mark` 선언을 `limit=100`으로 find(응답 문자열 `R100`) → 넣은 수 `n`과 `R100.Length`를 읽음 → `limit=n`, `limit=n-1`로 find(응답 `Rn`, `Rn1`) | `R100.Length`가 50,000 이하, `total` 90, `truncated` true, `n`이 90보다 작다. `Rn`이 `R100`과 같은 문자열이고 `Rn.Length + (Rn.Length - Rn1.Length)`가 50,000보다 크다(항목 JSON 길이가 모두 같으므로 하나를 더 넣으면 그만큼 길어진다) |
| `R02-A29` | 단위 테스트 | `CodeSemanticListRootsTests#ListRoots_ReturnsNameAndDescriptionOnly_WithoutOpening` | 루트 `main`(FX-A, `Description=메인`, `Configuration=Release`), `second`(FX-Cfg, 설명 없음) | `ListRoots()` | 배열 2개이고 항목의 키가 `name`, `description` 둘뿐이다. `main`의 `description`은 `메인`, `second`는 JSON null. 응답에 `SolutionPath`의 폴더 이름이나 `Release`가 없다. `Cache.OpenCount`가 두 루트 모두 0이고 `IsLoaded`가 false다 |
| `R02-A30` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#NewCsFileInProjectFolder_ReopensAndIsFound` | FX-A, `main` | find(R-A) → `Root/Lib/Extra2.cs`(`namespace Fx.Lib;` 빈 줄 `public static class Extra2 { public static int Go() => Api.Target(9); }`)를 새로 쓴다 → find | 둘째 응답의 `total` 5이고 `Lib/Extra2.cs`의 쓰는 곳이 있다. `OpenCount("main")` 2 |
| `R02-A31` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#DeletedDocument_ReopensAndIsGone` | FX-A, `main` | find(R-A) → `Root/Lib/Use.cs`를 지운다 → find | 둘째 응답의 `total` 1이고 `files`는 `App/Caller.cs` 하나다. `OpenCount("main")` 2 |
| `R02-A32` | 단위 테스트 | `CodeFindReferencesTests#Find_UnrestoredProject_WarnsWithProjectPath` | FX-Restore를 복원하지 않은 채 루트 `nr` | `Make`(7줄 `Make` 선언 위치)를 find | `total` 1(`Nr/Use.cs` 9줄). `warnings`에 `Root/Nr/Nr.csproj`의 절대 경로(`OrdinalIgnoreCase`)를 담은 문자열이 정확히 하나 있고 `warnings`는 그것뿐이다 |
| `R02-A33` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#RestoreAfterOpen_ReopensAndResolvesPackageType` | A32와 같은 입력 | `Make`를 find(여는 호출) → `Restore("Root/Nr.slnx")` → `Use.cs` 7줄에서 `name=Humanize`로 find | 둘째 응답에 오류가 없고 `total` 1(`Nr/Use.cs` 7줄)이다. `warnings` 키가 없다. `OpenCount("nr")` 2 |
| `R02-A34` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#OpenFailure_ThenFixed_NextCallOpens` | FX-A의 파일을 `Basic.slnx`만 빼고 쓰고 `Root/App/App.csproj`를 복원한다(프로젝트 참조로 `Lib`도 함께 복원된다. 2026-12-11 직접 실행). 루트 `late`의 `SolutionPath`는 `Root/Basic.slnx`(아직 없음) | find(R-A의 입력) → `Basic.slnx`를 쓴다 → find | 첫 호출은 `McpException`(루트 이름 `late` 포함)이고 그 뒤 `IsLoaded("late")` false, `OpenCount` 1. 둘째 호출은 R-A와 같은 응답이고 `OpenCount` 2 |
| `R02-A35` | 단위 테스트 | `CodeFindReferencesTests#Find_ResultOrder_IsOrdinalByPathThenLineColumn` | FX-Ord, 루트 `ord` | `Mark` 선언을 find. R-A의 호출도 부른다 | `files`의 `path`가 `O/B.cs`, `O/Z.cs`, `O/_u.cs`, `O/a.cs` 순이고(문자 코드 순), 파일마다 쓰는 곳이 `{7,13}`, `{7,25}`, `{8,13}` 순이다. `total` 12. R-A의 `files`는 `App/Caller.cs`, `Lib/Use.cs` 순이다 |
| `R02-A36` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_NameWithTwoCandidates_UsesFirstColumn` | FX-A, `main` | `Lib/Use.cs` 7줄에서 `name=Target`으로 find | R-A와 같다(`column=25`로 부른 결과와 같다) |
| `R02-A39` | 단위 테스트 | `CodeFindReferencesTests#Find_NoConfiguration_EnablesDebugRegion` | FX-Cfg, `Configuration`을 주지 않은 루트 `cfg` | `Hit` 선언(5줄 24열)을 find | `total` 2이고 `Cfg.cs`의 쓰는 곳이 `{10,9}`, `{11,9}`다(13줄 없음) |
| `R02-A40` | 단위 테스트 | `CodeFindReferencesTests#Find_NoWarnings_OmitsWarningsKey` | FX-A, `main` | R-A의 호출 | 응답 JSON 최상위에 `warnings` 키가 없다(`code_symbol_info` 쪽은 `T02_02`) |
| `R02-A41` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#OneOfTwoWaitersCancelled_OtherGetsResult` | FX-A, `main`, `OpenGate`는 `TaskCompletionSource`를 기다리며 취소 토큰이 취소되면 풀리는 함수 | R-A 호출 둘을 각자의 `CancellationTokenSource`(A, B)로 시작 → `WaiterCount("main")` 2가 될 때까지 기다림 → A 취소 → `WaiterCount`가 1이 될 때까지 기다림 → 게이트를 풀고 B를 기다림 | A의 호출은 `OperationCanceledException`(파생 포함)으로 끝난다. B는 `McpException` 없이 R-A와 같은 응답을 받는다. `OpenCount("main")` 1 |
| `R02-A42` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#AllWaitersCancelled_OpenStopsAndNextCallReopens` | FX-A, `main`, `OpenGate`는 열기가 시작하면 "시작함" 신호를 내고 곧바로 끝나는 함수 | R-A 호출 하나를 `CancellationTokenSource`로 시작 → "시작함" 신호를 기다림 → 취소 → 호출이 끝나기를 기다림 → `OpenEndCount("main")`이 1이 될 때까지(30초 제한) 기다림 → `IsLoaded` 확인 → 같은 호출을 취소 없이 다시 부름 | 첫 호출은 `OperationCanceledException`(파생 포함)으로 끝난다. 열기가 끝난 뒤 `IsLoaded("main")` false, `OpenCount("main")` 1. 둘째 호출은 R-A와 같은 응답이고 `OpenCount("main")` 2, `IsLoaded` true |
| `R02-A43` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_NameWithoutAtSign_MatchesAtPrefixedIdentifier` | FX-At, 루트 `at` | `Lib/At.cs` 8줄에서 `name=class`로 find, 8줄 16열(`column`)로 find | 두 응답이 같고 `total` 1이다(오류 없음) |
| `R02-A44` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_NameSkipsNullSymbolCandidates` | FX-At, `at` | `Lib/At.cs` 11줄에서 `name=Target`으로 find, 11줄 54열(`column`)로 find | 두 응답이 같고 `total` 1이다(`Lib/At.cs`의 11줄 54열 자신의 쓰는 곳. `Api.Target`의 쓰는 곳은 이 한 곳이다) |
| `R02-A45` | 단위 테스트 | `CodeFindReferencesExclusionTests#Find_ObjOfProjectOutsideRoot_CountsAsGeneratedNotOutsideRoot` | FX-Excl, `excl` | `Poco`를 find(`R02-A19`와 같은 응답) | `excluded.outsideRoot`가 4다(`Other/PocoOther.cs`·`Outside/PocoOutside.cs`만). `Other/obj/Gen/PocoOtherObj.cs`의 2곳은 `generated`에 들어 있어, `generated`에서 `Lib/obj/Generated/PocoObj.cs` 2곳과 소스 생성기 문서 `S`곳을 빼면 2다 |
| `R02-A46` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#NewFileUnderProjectBinObj_DoesNotReopen` | FX-A, `main` | find(R-A) → `Root/Lib/obj/Created.cs`, `Root/Lib/bin/Created2.cs`(폴더가 없으면 만든다. 안에 `Api.Target(10)`을 부르는 클래스)를 새로 쓴다 → find | 둘째 응답이 R-A와 같다. `OpenCount("main")` 1 |
| `R02-A47` | 단위 테스트 | `CodeFindReferencesExclusionTests#Find_FileUnderNestedBinFolder_IsIncluded` | FX-Excl, `excl` | `R02-A19`와 같은 find | `files`에 `Lib/src/bin/Helper.cs`가 있고 그 항목의 쓰는 곳이 `{5,19}`, `{5,38}`이다 |
| `R02-A49` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_PositionInInactiveRegionOfFirstDocument_StillResolves` | FX-Multi, `multi` | `Mt/Over.cs` 20줄 38열(`column`)과 20줄 `name=Plain`으로 find. `Plain` 선언을 13줄 24열로 find | 세 응답이 오류 없이 같고 `total` 3이다 |
| `R02-A50` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_PathWithDifferentCase_EqualsActualCase` | FX-A, `main` | `Lib/Api.cs` 12줄 23열을 `path=lib/API.cs`와 `path=Lib/Api.cs`로 find | 두 응답이 같다(R-A). 파일 시스템이 대소문자를 가리는 곳이면 `Assert.Inconclusive` |
| `R02-A51` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#MissingLinkedFile_OpensWithoutErrorAndNoReopen` | FX-Link(`Shared/Late.cs`가 없는 채), 루트 `link` | `Api.Target`(`Lib/Api.cs` 5줄 23열)을 find → 같은 호출을 한 번 더 | 두 호출 모두 오류 없이 `total` 1이고 `Shared/Existing.cs`가 있다. `OpenCount("link")` 1 |
| `R02-A52` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#LinkedFileOutsideProjectFolder_AppearsAndDisappears` | FX-Link, `link` | find(A51의 호출) → `Root/Shared/Late.cs`를 쓴다 → find → `Late.cs`를 지운다 → find | 둘째 응답은 `total` 2로 `Shared/Existing.cs`와 `Shared/Late.cs`(`Api.Target(2)`)가 있다. 셋째 응답은 `total` 1로 `Shared/Late.cs`가 없다. `OpenCount("link")`는 둘째 호출 뒤 1, 셋째 호출 뒤 2 |
| `R02-A53` | 단위 테스트 | `CodeSemanticWorkspaceLifecycleTests#DeletedLinkedFileThatExistedAtOpen_IsGone` | FX-Link, `link` | find(A51의 호출) → `Root/Shared/Existing.cs`를 지운다 → find | 둘째 응답은 `total` 0이고 `Shared/Existing.cs`가 없다. 오류가 없다 |
| `R02-A54` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_NameCandidatesDifferInFirstDocument_Throws` | FX-Multi, `multi` | `Mt/Over.cs` 22줄에서 `name=Foo`로 find | `McpException`이고 메시지에 `Foo`, `22`, `39`, `49`가 있다 |
| `R02-A55` | 단위 테스트 | `CodeFindReferencesPositionTests#Find_NameCandidatesDifferOnlyInLaterDocument_UsesFirstDocument` | FX-Multi, `multi` | `Mt/Over.cs` 23줄에서 `name=Qux`로 find, 23줄 39열(`column`)로 find | 두 응답이 오류 없이 같다 |
| `R02-A57` | 단위 테스트 | `CodeFindReferencesTests#Find_SameFileImportedWithDifferentCase_CountsOnce` | FX-Dup(Windows 전용), 루트 `dup` | `Mark` 선언(`Lib/Mark.cs` 5줄 24열)을 find | `total` 2이고 `files`가 둘이다. `Lib/Mark.cs`의 쓰는 곳이 7줄 하나이고, 경로가 `Common/Use.cs`(`OrdinalIgnoreCase`)인 항목의 쓰는 곳이 `{5,45}` 하나다 |

보조 시험(수용 기준에 매이지 않는 `C02-E1`·`C02-I1`·`C02-I4`·`R02-R5` 항목): `CodeSemanticRegistrationTests#WithCodeSemanticTools_ReturnsSameBuilder`(`C02-I1` 출력), `#WithCodeSemanticTools_RegisteredRootsAreNotAffectedByLaterChanges`(`C02-E1` 불변 조건: 등록 뒤 원래 `CodeSemanticRoot`의 `Name`·`SolutionPath`를 바꿔도 등록된 옵션 값이 그대로), `#WithCodeSemanticTools_SolutionPathIsNormalized`(상대 조각이 든 절대 경로가 `Path.GetFullPath` 결과로 정리됨), `CodeFindReferencesTests#Find_CsprojRoot_OpensProject`(루트 `SolutionPath`가 `Root/Lib/Lib.csproj`라 루트 폴더가 `Root/Lib`인 FX-A에서 `path=Api.cs`, 12줄 23열(`Target(int)` 선언)을 find하면 `files`가 `path`가 `Use.cs`인 항목 하나이고 그 쓰는 곳이 `{7,25}`, `{7,41}`, `{8,26}`이다. `OpenProjectAsync` 경로). 모두 통과해야 절차 U가 통과다.

## 원칙 점검

- 적용 규칙: `workflow/spec-driven.md`(승인된 `R02-R1`·`R02-R2`·`R02-R4`~`R02-R18`·`R02-R22`~`R02-R27`·`R02-R30`만 구현, 이 스펙의 진행 범위 밖 항목은 더하지 않음, 커밋·push는 사용자 승인 뒤), `workflow/code-naming.md`(영어 식별자·시험 이름, 규칙·절차를 이유로 드는 주석 없음), `workflow/ownership-design.md`(`CodeWorkspaceCache`가 `IDisposable`로 작업 공간 소유를 가지고 서비스 공급자가 닫음, 등록 옵션은 복사본이고 읽기 전용으로 내보냄, 스냅숏은 불변이고 쥐고 있다는 표시를 `IDisposable`로 돌려줌, 가변 정적 상태 없음), `workflow/repository-content.md`(저장소에 두는 문서·코드에 절대 경로·개인 정보 없음, 이 태스크 문서의 시험 폴더는 임시 폴더라고만 적음), `dotnet/project-creation.md`(새 프로젝트 없음, 기존 MSTest·`net10.0`·`Directory.Packages.props` 중앙 관리), `dotnet/nuget-package-selection.md`(`Microsoft.CodeAnalysis.CSharp.Workspaces`·`Workspaces.MSBuild` 5.12.0은 nuget.org 안정 버전 가운데 가장 높고 `nuget_check_vulnerabilities`에서 취약 false·deprecated false, 전이 패키지도 `dotnet list package --include-transitive`로 취약·deprecated 없음), `git/commit-message.md`(`feat: [code-analysis/T02_01] #10 ...`), `git/github-issue.md`(일감 #10), `shell/powershell-windows.md`(`dotnet` 명령 실행 방식), 전역 `mcp-verification.md`(검증 경로 "단위 테스트, 실제 MCP 호출 아님"을 보고서에 적음). `portable-python.md`는 Python을 쓰지 않아 해당 없음.
- 충돌: `workflow/ownership-design.md`의 "예상할 수 있는 실패는 반환값으로"와 달리 Tool은 `McpException`을 던진다. 저장소의 다른 Tool이 그렇게 하고 `C02` 공통 오류 표가 `McpException`을 정한다. `dotnet/nuget-pack.md`는 이 태스크가 패키징을 하지 않아 해당 없음(`T02_03`이 적용).
