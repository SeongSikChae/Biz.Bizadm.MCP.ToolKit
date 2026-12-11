---
출처: R02-R1, R02-R3, R02-R19, R02-R20, R02-R21, R02-R22, R02-R31, D02_01, D02_03, D02_04, D02_06
상태: 끝남
태스크 검토: 끝남(4회차, 2026-12-11)
구현 후 검토: 중단(2회차, 2026-12-11, 사용자 요청)
---

# T02_02 심볼 정보 Tool 구현과 세 Tool 등록 확인

이 태스크는 `R02` 구현의 둘째 몫이다. `code_symbol_info`를 만들고, 세 Tool이 모두 갖춰진 등록(`R02-R1`, `R02-R3`)을 확인하며, 공통 오류 표 전체(`R02-R22`)를 두 Tool에 대해 확인한다. `T02_01`이 끝난 상태(등록 확장 메서드, 작업 공간 캐시, 위치 해석, `code_find_references`, `code_semantic_list_roots`, 시험 도우미·공통 시험 입력)에서 시작하며, `T02_01`이 만든 `CodeSemanticTools.cs`·`CodeSemanticTestSupport.cs`·`CodeSemanticFixtures.cs`·`CodeSemanticRegistrationTests.cs`를 이어 고친다(같은 파일을 겹쳐 고치지 않도록 `T02_01`이 끝나고 나서 시작한다). 이 문서가 "공통 시험 입력 FX-A" 같은 묶음을 부르면 `T02_01`의 "공통 시험 입력"에 적힌 그 묶음이다.

## 읽을 것

- 요구사항: `R02-R1`, `R02-R3`, `R02-R19`~`R02-R22`, `R02-R31`. `R02-R4`·`R02-R11`·`R02-R12`·`R02-R25`는 `T02_01`이 만든 캐시가 맡고, 이 태스크는 그 동작이 `code_symbol_info`에도 같은지만 본다
- 수용 기준: 아래 "검증 방법 표"의 `R02-A`
- 결정: `D02_01`, `D02_03`, `D02_04`, `D02_06`
- 계약: `C02-I3`, `C02-I2`·`C02-I4`의 힌트(등록 확인), `C02` "공통"(용어·입출력 모양·오류 표)
- 스펙 `R02`의 "전제"와 "범위 밖"(외부 DLL 심볼의 정의 위치·문서 주석을 만들지 않음)
- 이미 있는 코드(`T02_01`이 만든 것): `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeSemantic/CodeSemanticTools.cs`(`FindReferences`, `ListRoots`), `CodeSemantic/CodeLocationResolver.cs`(위치 해석), `CodeSemantic/CodeLocationClassifier.cs`(결과에서 뺄 위치 가르기), `CodeSemantic/CodeWorkspaceCache.cs`, `CodeSemantic/CodeReferenceSearch.cs`(응답 만들기 모양), `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeSemantic/CodeSemanticTestSupport.cs`·`CodeSemanticFixtures.cs`
- 따라 만들 기존 코드: `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeAnalysis/CodeAnalysisRegistrationTests.cs`와 `CodeAnalysisErrorTests.cs`(Tool 목록·힌트·스키마를 읽는 방식, `[DynamicData]` 오류 행)

## 고칠 파일

새 파일(이름은 제안):

- `src/Biz.Bizadm.MCP.ToolKit/CodeSemantic/CodeSymbolDescription.cs`: 내부. 스냅숏과 입력으로 `code_symbol_info` 응답 문자열을 만든다
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeSemantic/CodeSymbolInfoTests.cs`, `CodeSemanticErrorTests.cs`, `CodeSemanticSharedBehaviorTests.cs`
- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/V02_02_심볼_정보_Tool_구현과_세_Tool_등록_확인.html`: 검증 보고서

고치는 기존 파일:

- `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeSemantic/CodeSemanticTools.cs`: `SymbolInfo` 메서드를 더한다(`code_symbol_info`)
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeSemantic/CodeSemanticFixtures.cs`: 이 문서의 새 묶음(FX-Case, FX-Doc, FX-Stray)을 더한다
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/CodeSemantic/CodeSemanticRegistrationTests.cs`: `R02-A1`, `R02-A3`, `R02-A4` 시험을 더한다
- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/R02_참조_찾기와_심볼_정보.md`, `C02_계약.md`, `D02_01`, `D02_03`, `D02_04`, `D02_06`: 검증 뒤 상태·"최신 검증"·"지금 동작"·"파일"·"코드" 칸·번호 대장(spec-driven 4절 문서 맞춤). 이 태스크가 끝나면 `T02_01`이 남긴 `R02-R1`·`R02-R3`·`R02-R19`~`R02-R22`·`R02-R31`과, 두 Tool을 모두 다루는 기준 `R02-A5`·`R02-A13`·`R02-A14`·`R02-A32`·`R02-A40`의 최신 검증, 그 기준이 대상인 `R02-R4`·`R02-R11`·`R02-R12`·`R02-R25`의 상태를 맞춘다

고치지 않는 것: `ReadMe.md`(`T02_03`), 패키지 참조·`Version`, `CodeAnalysis`(1단계) 코드, 작업 공간 캐시(`T02_01`의 동작. 이 태스크의 시험이 캐시의 결함을 드러내면 그 결함을 이 태스크에서 고친다).

## 할 일

### 단계 1: `code_symbol_info` (`C02-I3`, `R02-R19`~`R02-R22`, `R02-R31`)

- 매개변수는 `string? root = null`, `string? path = null`, `int? line = null`, `int? column = null`, `string? name = null`, `CancellationToken cancellationToken = default`이고 메서드는 `Task<string> SymbolInfo(...)`다(Tool 이름은 `[McpServerTool(Name = "code_symbol_info", ...)]`). 본문은 `FindReferences`와 같이 `T02_01` 단계 4의 1번(열기 전 검사) → `GetSnapshotAsync` → 위치 해석(`CodeLocationResolver`)을 거쳐 `CodeSymbolDescription`으로 응답을 만든다. 스냅숏은 응답을 다 만든 뒤 놓는다.
- `kind`는 `symbol.Kind.ToString()`, `typeKind`는 심볼이 `ITypeSymbol`일 때만 `TypeKind.ToString()`(아니면 키 없음), `display`는 `symbol.ToDisplayString()`(기본 형식)이다. 응답 키 순서는 `kind`, `typeKind`, `display`, `definitions`, `summary`, `excluded`, `warnings`다.
- 정의 위치: `symbol.Locations`를 돈다. `IsInMetadata`인 위치는 `excluded.metadata`에 센다. `Locations`가 하나 이상이고 모두 외부 DLL 위치이면 외부 DLL 심볼이라 `definitions`·`summary` 키를 넣지 않는다(`excluded.metadata`는 그 위치 수). 그 밖에는 소스 위치마다 `T02_01`의 `CodeLocationClassifier`로 가른다: 소스 생성기 문서의 위치(`스냅숏 솔루션.GetDocument(Location.SourceTree)`가 `SourceGeneratedDocument`. 2026-12-11 직접 실행: 소스 생성기가 만든 `partial` 부분이 이 검사로 가려진다)와 프로젝트 폴더 바로 아래 `bin`·`obj` 폴더 아래는 `excluded.generated`, 그 밖에 루트 폴더 아래가 아니면 `excluded.outsideRoot`에 세고, 남은 위치가 `definitions`다. 위치가 하나도 없는 심볼(`Locations`가 비었음)은 외부 DLL 심볼이 아니므로 `definitions`는 빈 배열이다.
- `definitions` 항목은 `{ "path", "line", "column", "text" }`다. `path`는 `T02_01`의 응답 `path` 규칙(루트 폴더 기준 상대, `/` 구분, `FilePath` 글자 그대로), `line`·`column`은 `Location.GetLineSpan().StartLinePosition`에 1을 더한 값, `text`는 그 줄의 글(스냅숏의 글에서)을 앞뒤 공백을 뗀 것이다. 결과 순서(`path`를 `StringComparer.Ordinal`로, 같은 `path` 안에서는 줄, 열 오름차순)로 넣는다.
- `summary`: `symbol.GetDocumentationCommentXml()`을 XML로 읽어 `summary` 요소의 내용만 쓴다. 글 노드는 그대로, 요소는 `cref`·`name` 속성이 있으면 그 속성 값, 없으면 그 요소 안의 글(재귀)로 바꾸고, `char.IsWhiteSpace` 문자가 이어진 곳을 한 칸으로 줄이고 앞뒤 공백을 뗀다. 자르지 않는다. `summary` 요소가 없거나 결과가 빈 문자열이면 키를 넣지 않는다(문서 주석이 없는 심볼의 `GetDocumentationCommentXml()`은 빈 문자열이다. 2026-12-11 직접 실행). XML로 읽을 수 없는 경우(문서 주석 형식이 깨진 심볼은 `GetDocumentationCommentXml()`이 `<!-- Badly formed XML comment ignored for member "…" -->` 한 줄을 준다. 2026-12-11 직접 실행)도 `summary` 요소가 없는 것으로 보아 키를 넣지 않고, 나머지 필드는 그대로 돌려준다. `cref` 값은 Roslyn이 만든 이름 그대로다(`<see cref="Api"/>`는 `T:Fx.Lib.Api`, 2026-12-11 직접 실행). `cref`와 `name`이 함께 있을 때 어느 쪽을 쓰는지, `summary` 요소가 여럿일 때의 처리는 `C02`가 정하지 않았다(위험 2번).
- 응답 글자 수가 50,000자(JSON 문자열의 `Length`)를 넘으면 `McpException`을 던진다. 메시지는 받은 줄 번호와 상한 50000을 담는다(`50000`·`50,000` 어느 쪽이든). `code_find_references`와 달리 줄이지 않는다.

확인: 단계 4의 `R02-A24`~`R02-A27`, `R02-A48` 시험이 통과

### 단계 2: 세 Tool 등록 확인 (`R02-R1`, `R02-R3`)

- 등록 코드는 `T02_01`에서 `WithTools<CodeSemanticTools>()`로 이미 `[McpServerToolType]` 클래스를 통째로 등록하므로, `SymbolInfo`에 `[McpServerTool]`을 달면 세 Tool이 모두 등록된다. 힌트는 `ReadOnly = true`, `Idempotent = true`, `Destructive = false`, `OpenWorld = false`다. `[Description]`에는 한국어로 하는 일과 응답 모양(`definitions`는 소스 위치만, 외부 DLL 심볼이면 `definitions`·`summary`가 없다는 것, `column`과 `name` 가운데 하나를 준다는 것)을 적고 매개변수마다 `[Description]`을 단다.
- `WithCodeSemanticTools`와 `WithCodeAnalysisTools`는 서로 다른 옵션 형식과 서로 다른 Tool 이름을 쓰므로 한 서버에 함께 등록해도 서로의 서비스를 바꾸지 않는다(`T02_01`에서 `CodeSemanticOptions`·`CodeWorkspaceCache`만 더한다). 이 동작을 `R02-A3`·`R02-A4` 시험이 확인한다.

확인: 단계 4의 `R02-A1`, `R02-A3`, `R02-A4` 시험이 통과

### 단계 3: 공통 동작이 `code_symbol_info`에도 같은지 확인 (`R02-R4`, `R02-R11`, `R02-R12`, `R02-R22`, `R02-R25`)

- `T02_01`의 위치 해석·캐시는 두 Tool이 함께 쓴다. 이 단계는 새 코드가 아니라 `R02-A5`, `R02-A13`, `R02-A14`, `R02-A32`, `R02-A40`과 공통 오류 표 전체(`R02-A28`)를 `code_symbol_info`로도 돌리는 시험이다.

확인: 단계 4의 공통 동작·오류 시험이 통과

### 단계 4: 시험 (`R02-A1`, `R02-A3`, `R02-A4`, `R02-A24`~`R02-A28`, `R02-A48`, `R02-A56`, 그리고 `R02-A5`·`R02-A13`·`R02-A14`·`R02-A32`·`R02-A40`의 심볼 정보 쪽)

- 아래 검증 방법의 표대로 시험 클래스·메서드를 만든다. `T02_01`의 시험 도우미(`CodeSemanticTestSupport`)·공통 시험 입력을 그대로 쓴다. 시험은 메서드 단위로 병렬 실행된다.

확인: 절차 U가 실패 0

### 단계 5: 검증과 문서 맞춤

- 검증 방법 표대로 확인하고 `V02_02_심볼_정보_Tool_구현과_세_Tool_등록_확인.html`에 적는다. `T02_01`과 합쳐 `R02-R1`~`R02-R27`, `R02-R30`, `R02-R31`과 `R02-A1`~`R02-A36`, `R02-A39`~`R02-A57`이 통과했는지 맞춰 보고(`R02-R28`·`R02-R29`, `R02-A37`·`R02-A38`은 `T02_03`), 통과한 기준의 "최신 검증", 요구사항·계약 항목 상태, 스펙 "지금 동작"·"파일", 계약·결정의 "코드" 칸, 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절).
- 보고서의 "정해야 할 것"에 위험 2번의 항목별로 구현이 고른 동작을 적고, 검증 경로를 "단위 테스트(실제 MCP 호출 아님)"로 적는다.

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

1. **`R02-A25`의 소스 생성기 위치 수는 SDK에 따른다.** `[JsonSerializable]`을 단 `partial` 형식의 소스 생성기 위치가 이 SDK(11.0.100)에서 6곳이다. SDK나 `System.Text.Json` 소스 생성기가 바뀌면 달라진다. 시험은 그 수를 시험 안에서 독립으로 세어 견주고 1 이상임만 요구한다.
2. **문서가 정하지 않아 구현이 고르는 동작.** 이 태스크는 정하지 않고 시험도 하지 않는다(시험 입력에 넣지 않는다). 구현은 한쪽을 고르고 무엇을 골랐는지 보고서의 "정해야 할 것"에 적어 사용자가 보게 한다.
   - `summary` 요소 안의 요소에 `cref`와 `name`이 함께 있을 때 어느 값을 쓰는지.
   - `summary` 요소가 둘 이상일 때(첫 요소만 쓰는지 모두 잇는지). 이 저장소의 일반적 문서 주석에는 없다.
   - `<inheritdoc/>`만 있는 심볼의 `summary`: `GetDocumentationCommentXml()`은 펼치지 않은 글을 주므로 `summary`가 없을 수 있다.
   - 소스 위치가 없는 심볼(암시 멤버, 네임스페이스 등)의 `definitions`가 빈 배열이라는 것은 `C02`의 글자 그대로의 읽기이고, 이런 심볼을 시험 입력에 넣지 않는다.
3. **`R02-A3`의 응답 비교는 Tool 메서드 호출로 한다.** `WithCodeAnalysisTools`의 세 Tool은 옵션으로 만든 `CodeAnalysisTools` 객체의 메서드를 직접 불러 응답 문자열을 비교하고, 목록·스키마·힌트는 `McpServerTool.ProtocolTool`의 JSON을 비교한다. MCP 프로토콜 요청을 거치는 호출은 시험하지 않는다.
4. **`R02-A56`은 대소문자를 가리지 않는 파일 시스템(Windows)에서만 돌린다.** 그렇지 않으면 `Assert.Inconclusive`다.
5. **`R02-A48`은 50,000자가 넘는 문서 주석 파일을 임시 폴더에 쓴다.** 약 60KB다.
6. **검증 경로는 단위 테스트이고 실제 MCP 호출이 아니다.** 보고서에 "검증 경로: 단위 테스트(실제 MCP 호출 아님)"로 적는다.

## 검증 방법

### 절차

- 절차 B: 저장소 루트에서 `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`. 기준은 경고 0·오류 0이다(`T02_01` 끝난 상태에서).
- 절차 U: `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj --filter "FullyQualifiedName~Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic"`. 구현 뒤 전체 시험(`--filter` 없음)도 한 번 돌려 실패 0인지 본다.

### 공통 시험 입력

`T02_01`의 FX-A, FX-Excl, FX-Link, FX-Multi, FX-At, FX-Broken, FX-Restore, FX-Empty, FX-Missing을 그대로 쓴다. 새 묶음은 아래다.

- **FX-Case** (Windows 전용. 복원: `Root/Case.slnx`). 디스크에는 폴더 `Root/Proj/`(대문자 `P`)가 있고, `Root/Case.slnx`는 프로젝트를 `proj/PROJ.csproj`(디스크와 대소문자가 다름)로 적는다(`<Solution>` 아래 `<Project Path="proj/PROJ.csproj" />`). `Root/Proj/Proj.csproj`: `T02_01`의 `Csproj()`. `Root/Proj/Sub/Thing.cs`: `namespace Fx.CaseSol;` 빈 줄 `public static class Thing` `{` `    public static int Value() => 1;`(5줄, `Value` 23열) `}`. `Root/Proj/Caller.cs`: `namespace Fx.CaseSol;` 빈 줄 `public static class Caller` `{` `    public static int Get() => Thing.Value();`(5줄) `}`. 이 입력으로 연 작업 공간의 프로젝트 파일 경로와 문서 `FilePath`는 솔루션 글의 대소문자(`Root\proj\PROJ.csproj`, `Root\proj\Caller.cs`, `Root\proj\Sub\Thing.cs`)를 따른다(2026-12-11 직접 실행).
- **FX-Doc** (복원: `Root/Doc.slnx`). `Doc.slnx`는 `D/D.csproj` 하나, `D.csproj`는 `Csproj()`. `Root/D/Big.cs`는 시험이 만든다: `namespace Fx.Doc;`, 빈 줄, `/// <summary>`, 이어서 `/// ` 다음에 `word` 100개를 공백으로 이은 줄(약 504자) 120줄, `/// </summary>`, `public static class Big`, `{`, `}`. 문서 주석 글이 50,000자를 넘는다. `class Big`는 125줄이다. `Root/D/Small.cs`도 쓴다(주석은 5~6줄이고 `M`은 7줄이다. 위치는 `Locate`로 구한다):

```
namespace Fx.Doc;

public static class Small
{
    /// <summary>Uses <c>x</c>,  <paramref name="p"/>
    /// and <see cref="T:System.String"/>.</summary>
    public static void M(int p) { }
}
```

  `Root/D/Broken.cs`도 쓴다(문서 주석 형식이 깨진 입력. `Less`는 6줄 24열):

```
namespace Fx.Doc;

public static class Broken
{
    /// <summary>Returns true when a < b.</summary>
    public static bool Less(int a, int b) => a < b;
}
```
- **FX-Stray**: FX-A에 더해 `Root/Stray/Stray.cs`(`namespace Fx.Stray;` 빈 줄 `public static class Stray` `{` `}`)를 쓴다. 이 파일은 어느 프로젝트 폴더에도 들지 않아 작업 공간의 문서가 아니다.
- **시험 입력 요약**(기대 결과가 쓰는 FX-A의 위치): `Api.Target(int)` 선언 `Lib/Api.cs` 12줄 23열, `Api` 형식 선언 6줄 21열, `Unused` 선언 16줄 23열, `Use.cs` 14줄의 `Trim`(`s.Trim()`의 `Trim` 위치. `Locate`로 구함).

### 검증 방법 표

시험 클래스는 모두 네임스페이스 `Biz.Bizadm.MCP.ToolKit.Tests.CodeSemantic`에 있다. 종류는 모두 단위 테스트이고 실행은 절차 U다. `Tool`은 해당 묶음의 루트를 등록한 `CodeSemanticTools`, "info"는 그 `SymbolInfo`, "find"는 `FindReferences`다. "같다"는 `JsonNode.DeepEquals`다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R02-A1` | 단위 테스트 | `CodeSemanticRegistrationTests#WithCodeSemanticTools_RegistersThreeToolsWithSchemaAndHints` | 없음 | `ServiceCollection`에 `AddMcpServer().WithCodeSemanticTools(루트 1개)` → `GetServices<McpServerTool>()`에서 이름이 `code_`로 시작하는 Tool을 모은다 | 이름이 정확히 `code_find_references`, `code_semantic_list_roots`, `code_symbol_info`. 입력 스키마 `properties` 이름은 각각 (`column`, `limit`, `line`, `name`, `path`, `root`), (빈 객체 `{}`), (`column`, `line`, `name`, `path`, `root`)이고 셋 다 스키마에 `required`가 없다. `ReadOnlyHint` true, `IdempotentHint` true, `DestructiveHint` false, `OpenWorldHint` false가 셋 모두 |
| `R02-A3` | 단위 테스트 | `CodeSemanticRegistrationTests#BothRegistrations_KeepCodeAnalysisToolsUnchanged` | 공급자 X: `WithCodeAnalysisTools(루트 `a`, 임시 폴더에 `a.cs`: `class A { }`)`만. 공급자 Y: 같은 설정의 `WithCodeAnalysisTools`와 `WithCodeSemanticTools(루트 1개)` 둘 | 두 공급자에서 `GetServices<McpServerTool>()`로 이름이 `code_`로 시작하는 Tool을 모은다. `code_list_roots`, `code_outline`, `code_find_declarations` 셋의 `ProtocolTool`을 JSON으로 직렬화해 견준다. 각 공급자의 `CodeAnalysisOptions`로 `new CodeAnalysisTools(옵션)`을 만들어 `ListRoots()`, `Outline("a", "a.cs")`, `FindDeclarations("a", "A")`를 부른다 | Y의 Tool 이름이 정확히 위 셋과 이 스펙의 셋(여섯 개)이다. 세 `ProtocolTool` JSON이 X와 Y에서 같다. 세 호출의 응답 문자열이 X와 Y에서 같다 |
| `R02-A4` | 단위 테스트 | `CodeSemanticRegistrationTests#OnlySemanticRegistration_HasOnlySemanticTools` | 없음 | `WithCodeSemanticTools`만 등록한 서버에서 `code_`로 시작하는 Tool 이름을 모은다 | 정확히 `code_find_references`, `code_semantic_list_roots`, `code_symbol_info` 셋이고 `code_list_roots`·`code_outline`·`code_find_declarations`가 없다 |
| `R02-A5`(심볼 정보) | 단위 테스트 | `CodeSemanticSharedBehaviorTests#Info_FirstCallOpensWorkspace_NotBefore` | FX-A, `main` | 호출 전 `Cache.OpenCount("main")`·`IsLoaded("main")` → info(`Lib/Api.cs` 12줄 23열) | 호출 전 0, false. 호출 뒤 `OpenCount` 1, `IsLoaded` true이고 응답이 아래 `R02-A24`의 `Target(int)` 응답과 같다 |
| `R02-A13`(심볼 정보) | 단위 테스트 | `CodeSemanticSharedBehaviorTests#Info_ProjectLoadFailure_ReturnsAndWarns` | FX-Broken, 루트 `broken`. 기대 진단 메시지는 `T02_01`의 `R02-A13`과 같은 방법으로 구한다 | `Lib/Api.cs` 5줄 23열(`Target`)을 info | 오류 없이 `kind` `Method`이고 `warnings`에 기대 메시지마다 같은 문자열이 정확히 하나, `Bad/Bad.csproj`의 절대 경로를 담은 문자열이 하나 더 있다. `warnings` 항목 수는 기대 메시지 수 + 1 |
| `R02-A14`(심볼 정보) | 단위 테스트 | `CodeSemanticSharedBehaviorTests#Info_OpenFailure_ThrowsWithRootName`(`[DataRow]`) | 루트 `missing`(FX-Missing), `empty`(FX-Empty) | info(`root=missing`/`empty`, `path=Lib/Api.cs`, `line=1`, `column=1`) | 둘 다 `McpException`(정확히 그 형식)이고 메시지에 루트 이름이 있다. `missing`의 메시지에는 `T02_01`의 `R02-A14`와 같은 방법으로 구한 기대 예외 메시지가 그대로 들어 있다 |
| `R02-A24` | 단위 테스트 | `CodeSymbolInfoTests#Info_SourceMethodAndType_MatchDefinition` | FX-A, `main` | info(`Lib/Api.cs` 12줄 23열), info(`Lib/Api.cs` 6줄 21열), info(`Lib/Api.cs` 16줄 23열) | (1) `Target(int)`: `{"kind":"Method","display":"Fx.Lib.Api.Target(int)","definitions":[{"path":"Lib/Api.cs","line":12,"column":23,"text":"public static int Target(int value) => value;"}],"summary":"Returns value as is for T:Fx.Lib.Api.","excluded":{"outsideRoot":0,"generated":0,"metadata":0}}`와 같다(`typeKind` 키 없음). (2) `Api`: `{"kind":"NamedType","typeKind":"Class","display":"Fx.Lib.Api","definitions":[{"path":"Lib/Api.cs","line":6,"column":21,"text":"public static class Api"}],"summary":"Entry points.","excluded":{"outsideRoot":0,"generated":0,"metadata":0}}`와 같다. (3) `Unused`: `kind` `Method`, `display` `Fx.Lib.Api.Unused()`, `definitions` 한 항목(16줄 23열), `summary` 키 없음 |
| `R02-A25` | 단위 테스트 | `CodeSymbolInfoTests#Info_PartialTypeAcrossFiles_ListsOnlyKeptDefinitions` | FX-Excl, `excl`. `S2`는 시험 안에서 같은 솔루션을 `MSBuildWorkspace`로 따로 열어 `Ctx`의 `Locations` 가운데 `Solution.GetDocument(Location.SourceTree)`가 `SourceGeneratedDocument`인 것의 수로 센다 | `Lib/Ctx.cs` 6줄 22열(`Ctx`)을 info | `kind` `NamedType`, `typeKind` `Class`, `display` `Fx.Excl.Ctx`. `definitions`가 정확히 둘이고 차례로 `{"path":"Lib/Ctx.Extra.cs","line":3,"column":22,"text":"public partial class Ctx"}`, `{"path":"Lib/Ctx.cs","line":6,"column":22,"text":"public partial class Ctx : JsonSerializerContext"}`(경로 문자 코드 순에서 `Ctx.Extra.cs`가 `Ctx.cs`보다 앞이다). `excluded.outsideRoot` 1(`Outside/PocoOutside.cs`), `excluded.generated`는 `1 + S2`(`Lib/obj/Generated/CtxObj.cs` 1 + 소스 생성기 문서 `S2`곳), `excluded.metadata` 0. `S2`는 1 이상. `summary` 키 없음 |
| `R02-A26` | 단위 테스트 | `CodeSymbolInfoTests#Info_ExternalDllSymbol_CountsMetadataLocations` | FX-A, `main`. `M`은 시험 안에서 같은 솔루션을 따로 열어 `string.Trim()` 심볼의 `Locations` 가운데 `IsInMetadata`인 것의 수로 센다 | `Lib/Use.cs` 14줄의 `Trim`을 info | `excluded.metadata`가 `M`과 같고(`M`은 1 이상) `excluded.outsideRoot`·`excluded.generated`는 0이다 |
| `R02-A27` | 단위 테스트 | `CodeSymbolInfoTests#Info_ExternalDllSymbol_OmitsDefinitionsAndSummary` | 위와 같은 호출 | 응답 JSON을 읽는다 | `kind` `Method`, `display` `string.Trim()`이 있고 `definitions`·`summary` 키가 없다 |
| `R02-A28` | 단위 테스트 | `CodeSemanticErrorTests#Tools_FailWithMcpExceptionAndExpectedMessage`(`[DynamicData]`, 아래 행마다 info와 find 둘 다) | 루트 여섯: `main`(FX-A), `link`(FX-Link, `Shared/Late.cs`가 없는 채), `multi`(FX-Multi), `at`(FX-At), `empty`(FX-Empty), `missing`(FX-Missing). 루트마다 서로 겹치지 않는 폴더를 그 루트의 `Root`로 쓴다(묶음의 파일이 서로 덮어쓰지 않게). `main`에는 FX-Stray의 `Root/Stray/Stray.cs`도 쓴다. `Lib/Three.cs`는 3줄, 1줄이 `class A`(7글자)이다 | 아래 행의 입력으로 info와 find를 각각 부른다(행마다 오류 한 가지만 일으키는 입력) | 모두 `Assert.ThrowsExactlyAsync<McpException>`이고 메시지가 아래 "든 것"을 포함한다. (1) root null·`""`, `main`의 `Lib/Three.cs` 1줄 1열: 등록된 루트 이름 여섯 모두. (2) root `nope`: `nope`와 여섯 모두. (3) path null·`""`: 예외만 본다. (4) `main`, path가 `C:/x/a.cs`, `C:\x\a.cs`, `../a.cs`, `sub/../a.cs`, `..\a.cs`, `sub./a.cs`, `sub /a.cs`, `" "`, `/`: 받은 `path` 원문 그대로. (5) `main`, path `Lib/Lib.csproj`: 받은 경로. (6) 문서가 없거나 디스크에 파일이 없음: `main`의 `Lib/Nope.cs`(파일 없음), `main`의 `Stray/Stray.cs`(파일은 있지만 작업 공간의 문서가 아님), `link`의 `Shared/Late.cs`(작업 공간의 문서는 있지만 디스크에 파일이 없음): 받은 경로. (7) `main`, `Lib/Three.cs`, `column=1`로 `line`이 null이면 예외만 보고, `line` 0·-1·1000이면 받은 줄(`0`·`-1`·`1000`)과 `3`. (8) `column`과 `name`을 둘 다(`column=1`, `name=A`) 또는 둘 다 안 줌: 예외만 본다. (9) `Lib/Three.cs` 1줄에서 `column` 0·8·-3: 받은 열(`0`·`8`·`-3`)과 `7`. (10) `Lib/Three.cs` 1줄 `name=Nope`: `Nope`와 `1`. `multi`의 `Mt/Over.cs` 22줄 `name=Nope`: `Nope`와 `22`. (11) `multi`의 `Mt/Over.cs` 22줄 `name=Foo`: `Foo`, `22`, `39`, `49`. (12) 위치의 심볼이 null: `main`의 `Lib/Three.cs` 2줄 `column=1`(`{`): `2`와 `1`. `at`의 `Lib/At.cs` 11줄 `name=Nope`: `11`과 `Nope`. (13) 열기 실패: `missing`(`Lib/Api.cs` 1줄 `column=1`): `missing`과 `OpenSolutionAsync`가 던지는 기대 예외 메시지. `empty`: `empty`. 응답 글자 수 줄은 `R02-A48`이 맡는다 |
| `R02-A32`(심볼 정보) | 단위 테스트 | `CodeSemanticSharedBehaviorTests#Info_UnrestoredProject_WarnsWithProjectPath` | FX-Restore를 복원하지 않은 채 루트 `nr` | `Nr/Use.cs` 7줄의 `Make` 선언 위치를 info | 오류 없이 `kind` `Method`. `warnings`에 `Root/Nr/Nr.csproj`의 절대 경로(`OrdinalIgnoreCase`)를 담은 문자열이 정확히 하나 있고 `warnings`는 그것뿐이다 |
| `R02-A40`(심볼 정보) | 단위 테스트 | `CodeSemanticSharedBehaviorTests#Info_NoWarnings_OmitsWarningsKey` | FX-A, `main` | info(`Lib/Api.cs` 12줄 23열) | 응답 JSON 최상위에 `warnings` 키가 없다 |
| `R02-A48` | 단위 테스트 | `CodeSymbolInfoTests#Info_ResponseOver50000Chars_Throws` | FX-Doc, 루트 `doc` | `Big.cs`의 `class Big` 줄(125줄)의 `Big` 위치를 info | `McpException`(정확히 그 형식)이고 메시지에 `125`와 `50000` 또는 `50,000`이 있다 |
| `R02-A56` | 단위 테스트 | `CodeSymbolInfoTests#CaseDifferentSolutionPaths_ResponsePathsFollowFilePath` | FX-Case(Windows 전용), 루트 `case` | find(`path=Proj/Sub/Thing.cs`, `Thing.cs` 5줄 23열), info(같은 입력) | find의 `files`가 정확히 하나이고 그 `path`가 `proj/Caller.cs`(`StringComparison.Ordinal`로 같다). info의 `definitions`가 정확히 하나이고 그 `path`가 `proj/Sub/Thing.cs`(`Ordinal`로 같다) |

보조 시험(수용 기준에 매이지 않는 `C02-I3` 항목): `CodeSymbolInfoTests#Info_SummaryWhitespaceAndElementsAreFlattened`(FX-Doc의 `D/Small.cs`의 `M`을 info했을 때 `summary`가 `cref`·`name` 값만 남고 요소 안 글은 이어지며 공백이 한 칸으로 줄어든 문자열이다. 기대 `summary`는 `Uses x, p and T:System.String.`로, 같은 주석의 `GetDocumentationCommentXml()` 결과를 이 규칙대로 풀어 2026-12-11 직접 실행으로 확인했다), `CodeSymbolInfoTests#Info_MalformedDocComment_OmitsSummaryAndKeepsRest`(FX-Doc의 `D/Broken.cs` 6줄의 `Less`(위치는 `Locate`로 구함)를 info하면 오류 없이 `kind` `Method`, `display` `Fx.Doc.Broken.Less(int, int)`, `definitions`가 한 항목(6줄 24열)이고 `summary` 키가 없다. 값은 2026-12-11 직접 실행으로 확인했다). 모두 통과해야 절차 U가 통과다.

## 원칙 점검

- 적용 규칙: `workflow/spec-driven.md`(승인된 `R02-R1`·`R02-R3`·`R02-R19`~`R02-R22`·`R02-R31`만 구현, 이 스펙의 진행 범위 밖 항목은 더하지 않음, 커밋·push는 사용자 승인 뒤), `workflow/code-naming.md`(영어 식별자·시험 이름, 규칙·절차를 이유로 드는 주석 없음), `workflow/ownership-design.md`(응답을 만드는 부분은 스냅숏을 읽기만 하고 놓음, 가변 정적 상태 없음), `workflow/repository-content.md`(저장소 문서·코드에 절대 경로·개인 정보 없음), `dotnet/project-creation.md`(새 프로젝트·패키지 없음), `git/commit-message.md`(`feat: [code-analysis/T02_02] #10 ...`), `git/github-issue.md`(일감 #10), `shell/powershell-windows.md`(`dotnet` 명령 실행 방식), 전역 `mcp-verification.md`(검증 경로 "단위 테스트, 실제 MCP 호출 아님"을 보고서에 적음). `dotnet/nuget-pack.md`·`portable-python.md`는 패키징·Python을 쓰지 않아 해당 없음.
- 충돌: `workflow/ownership-design.md`의 "예상할 수 있는 실패는 반환값으로"와 달리 Tool은 `McpException`을 던진다. 저장소의 다른 Tool이 그렇게 하고 `C02` 공통 오류 표가 `McpException`을 정한다.
