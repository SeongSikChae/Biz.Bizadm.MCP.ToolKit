---
출처: R02-R28, R02-R29, D02_05
상태: 끝남
태스크 검토: 끝남(4회차, 2026-12-11)
구현 후 검토: 중단(2회차, 2026-12-11, 사용자 요청)
---

# T02_03 BuildHost 배포 확인과 ReadMe 운영 조건

이 태스크는 `R02` 구현의 마지막 몫이다. `T02_01`이 넣은 `Workspaces.MSBuild` 참조(`PrivateAssets="none"`)가 ToolKit을 NuGet 패키지로 받은 호스트의 빌드·게시 출력에 BuildHost 폴더를 실제로 싣는지 확인하고(`R02-R28`), `ReadMe.md`에 호스트 운영 조건을 적는다(`R02-R29`). `T02_01`·`T02_02`가 끝난 상태에서 시작한다(호스트가 실제 Tool을 불러야 하므로). 이 태스크는 코드를 고치지 않는 것이 원래 모양이다. 확인이 실패하면 `T02_01`의 csproj 참조를 고친다.

## 읽을 것

- 요구사항: `R02-R28`, `R02-R29`
- 수용 기준: `R02-A37`, `R02-A38`
- 결정: `D02_05`(전제: BuildHost가 `contentFiles`로 실리는 방식, `PrivateAssets="none"`·단일 파일 게시·`PATH`·SDK의 진단 근거)
- 스펙 `R02`의 "전제"
- 규칙 `dotnet/nuget-pack.md`(패키지 만들기 순서), `workflow/repository-content.md`(저장소 파일에 경로·개인 정보를 적지 않음)
- 이미 있는 코드(`T02_01`·`T02_02`가 만든 것): `src/Biz.Bizadm.MCP.ToolKit/CodeSemanticMcpServerBuilderExtensions.cs`, `src/Biz.Bizadm.MCP.ToolKit/Tools/CodeSemantic/CodeSemanticTools.cs`, `src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj`
- 기존 `ReadMe.md`의 "사용법" 아래 `### FTP Tool 등록`까지의 구성과 어투(한국어, `###` 소제목 아래 짧은 설명과 코드)

## 고칠 파일

고치는 기존 파일:

- `ReadMe.md`: "사용법" 아래 `### FTP Tool 등록` 절 뒤(`## 제공 Tool` 앞)에 소제목 하나를 더한다. 이름은 제안이며 `### 코드 의미 분석 호스트 운영 조건`이다.
- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/R02_참조_찾기와_심볼_정보.md`, `C02_계약.md`, `D02_05`: 검증 뒤 상태·"최신 검증"·"지금 동작"·"파일"·"코드" 칸·번호 대장(spec-driven 4절 문서 맞춤). 이 태스크가 끝나면 `R02-R28`·`R02-R29`와 `R02-A37`·`R02-A38`을 맞추고 `R02` 전체의 일관성을 점검한다

새 파일:

- `docs/feature/code-analysis/R02_참조_찾기와_심볼_정보/V02_03_BuildHost_배포_확인과_ReadMe_운영_조건.html`: 검증 보고서

고치지 않는 것: `src/`·`tests/`의 코드, 패키지 `Version`·`PackageTags`·`Description`, `ReadMe.md`의 다른 절(등록 방법과 Tool 목록을 이 스펙의 Tool로 더하는 일은 `R02-R29`에 없다).

## 할 일

### 단계 1: `ReadMe.md` 운영 조건 (`R02-R29`)

- 위 소제목 아래에 다음 내용을 한국어로 적는다. 조건마다 한 항목이며, 항목의 한 줄에 아래 "찾을 글"이 모두 들어 있어야 한다(`R02-A38`이 그 줄을 본다):

| 항목 | 찾을 글(한 줄에 모두) | 내용 |
| --- | --- | --- |
| `dotnet` 찾기 | `PATH`, `dotnet` | 서버 프로세스의 `PATH`에서 `dotnet`을 찾을 수 있어야 한다. `MSBuildWorkspace`가 열 때 BuildHost를 `dotnet`으로 띄운다. `PATH`에서 `dotnet`을 빼면 열기가 `dotnet.exe`를 시작하지 못해 예외로 끝난다(`D02_05` 근거) |
| SDK | `.NET SDK` | 열려는 솔루션에 맞는 .NET SDK가 설치돼 있어야 한다. 솔루션 폴더의 `global.json`이 요구하는 SDK가 없으면 열기가 예외로 끝난다(`D02_05` 근거) |
| 단일 파일 게시 | `IncludeAllContentForSelfExtract=true` | 호스트를 단일 파일(`PublishSingleFile`)로 게시하면 BuildHost DLL이 파일에 묶여 열기가 실패하므로 `-p:IncludeAllContentForSelfExtract=true`를 더해야 한다. 프레임워크 종속 빌드·게시는 별도 설정 없이 `BuildHost-net472`·`BuildHost-netcore` 폴더가 출력에 따라온다 |
| 미확인 1 | `서비스 계정`, `PATH`, `dotnet`, `미확인` | 서비스 계정으로 실행한 호스트의 `PATH`에서 `dotnet`을 찾는지는 확인하지 못했다(미확인) |
| 미확인 2 | `SDK`, `설치되지 않은`, `미확인` | .NET SDK가 설치되지 않은 PC에서의 동작은 확인하지 못했다(미확인). 설치되지 않은 SDK를 `global.json`으로 요구하게 흉내 내어서만 확인했다 |

- 위 표의 문장은 뜻을 정한 것이고 글은 `ReadMe.md`의 어투에 맞춰 쓴다. 새로 확인하지 않은 동작은 적지 않는다. 저장소에 올라가는 글이므로 개인 경로·계정 이름을 적지 않는다.

확인: 절차 R(`R02-A38`)

### 단계 2: BuildHost 배포 확인 (`R02-R28`)

- 아래 검증 방법의 절차 D대로 패키지를 만들어 로컬 폴더에서 받는 호스트를 빌드·게시하고, 출력의 BuildHost 폴더와 열기를 확인한다.
- 실패하면(폴더가 없거나 열기 예외) `Biz.Bizadm.MCP.ToolKit.csproj`의 `Microsoft.CodeAnalysis.Workspaces.MSBuild` 참조 모양(`PrivateAssets="none"`)과 `.nuspec` 의존성(`include="All"`)을 먼저 본다.

확인: 절차 D(`R02-A37`)

### 단계 3: 검증과 문서 맞춤

- 검증 방법 표대로 확인하고 `V02_03_BuildHost_배포_확인과_ReadMe_운영_조건.html`에 적는다. 통과한 기준의 "최신 검증", 요구사항·계약 항목 상태, 스펙 "지금 동작"·"파일", 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절). `T02_01`·`T02_02`가 이미 맞춘 항목과 합쳐 `R02` 전체(`R02-R1`~`R02-R31`, `R02-A1`~`R02-A57`)의 상태가 일관한지 본다.
- 보고서에 검증 경로(절차 D의 호스트 실행은 직접 실행이고 실제 MCP 서버 호출이 아님)와 `ReadMe.md`에 적은 "미확인" 두 항목이 그대로임을 적는다.

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

1. **전역 패키지 폴더에 같은 버전의 옛 ToolKit이 있으면 로컬 피드의 새 패키지가 무시된다.** 호스트가 `Biz.Bizadm.MCP.ToolKit` 1.9.0을 받을 때 `~/.nuget/packages`에 이미 같은 버전이 있으면 그것을 쓴다. 그 옛 패키지에는 `Roslyn` 의존성이 없어 호스트 빌드가 `CS0234`(`Microsoft.CodeAnalysis` 없음)로 실패한다(2026-12-11 직접 실행). 절차 D의 호스트 프로젝트는 `RestorePackagesPath`로 패키지를 작업 폴더의 새 폴더에 받게 해서 이를 피한다(같은 방식으로 호스트 빌드·게시·열기가 성공함을 2026-12-11 확인). 또 nuget.org에도 같은 id·버전(`Biz.Bizadm.MCP.ToolKit` 1.9.0, Bizadm MCP `nuget_list_versions`로 확인)이 있어, 원본 매핑이 없으면 먼저 답한 원본의 패키지를 받을 수 있다. 그 패키지는 Roslyn 의존성이 없어 같은 `CS0234`로 실패한다. 4번의 `nuget.config`가 이 패키지를 `local`에서만 받게 매핑한다(이 SDK에서 매핑 설정으로 로컬 패키지가 받아지고 나머지 패키지는 nuget.org에서 받아져 복원이 성공함을 2026-12-11 진단용 직접 실행으로 확인).
2. **호스트의 Tool 호출 부분은 구현 전이라 돌려 보지 못했다.** 절차 D의 호스트 `Program.cs`는 `T02_01`이 제안한 이름(`CodeSemanticTools`, `FindReferences`, `CodeSemanticRoot`, 네임스페이스)을 쓴다. 2026-12-11에는 Tool이 없어 같은 모양의 호스트를 `MSBuildWorkspace`를 직접 여는 코드로 바꿔 빌드·게시·실행했고(프로젝트 1개·문서 3개로 열림, 빌드·게시 출력에 BuildHost 폴더 둘이 있음), 1단계 `WithCodeAnalysisTools`로 같은 호스트 골격(`ServiceCollection`·`AddMcpServer`·`BuildServiceProvider`·Tool 목록 조회)이 빌드·실행되는 것도 확인했다. 구현이 이름을 달리 정했으면 호스트 코드를 그 이름에 맞춘다.
3. **패키지를 만드는 데 시간이 든다.** 절차 D의 `dotnet build ... --no-incremental`과 `dotnet pack`은 이 PC에서 합쳐 수 초였다(2026-12-11 직접 실행, 라이브러리 한 프로젝트). 호스트 복원은 새 패키지 폴더에 받으므로 네트워크가 필요하다(nuget.org에서 호스트의 전이 패키지를 받음. 같은 날 7초).
4. **로컬 피드 폴더와 작업 폴더는 저장소 밖 임시 폴더다.** 패키지를 NuGet 서버에 올리지 않는다(`nuget_push_package`를 쓰지 않는다). 확인이 끝나면 작업 폴더를 지운다.
5. **`ReadMe.md`의 두 "미확인"은 이 태스크가 확인하려는 대상이 아니다.** 서비스 계정 실행과 SDK 없는 PC는 이 PC에서 확인할 수 없어 "미확인"으로 적는 것이 `R02-R29`의 내용이다.

## 검증 방법

### 절차

- 절차 D(배포 확인): 임시 작업 폴더 `<작업>`을 저장소 밖에 새로 만든다(예: `Path.GetTempPath()` 아래 GUID 폴더). 저장소 루트에서:
  1. `dotnet build src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj -c Release --no-incremental` (경고 0·오류 0)
  2. `dotnet pack src/Biz.Bizadm.MCP.ToolKit/Biz.Bizadm.MCP.ToolKit.csproj -c Release --no-build -o <작업>/feed` (`.nupkg`와 `.snupkg`가 만들어진다. `dotnet/nuget-pack.md`의 순서)
  3. `.nupkg`의 `.nuspec`에서 `Microsoft.CodeAnalysis.Workspaces.MSBuild` 의존성에 `include="All"`이 있는지 본다(예: Git Bash에서 `unzip -p <작업>/feed/Biz.Bizadm.MCP.ToolKit.<버전>.nupkg Biz.Bizadm.MCP.ToolKit.nuspec`). `<버전>`은 csproj의 `Version`(2026-12-11 1.9.0)이다.
  4. 호스트 프로젝트를 `<작업>/host`에 만든다. `Host.csproj`(`<버전>`은 위와 같다):

```
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RestorePackagesPath>$(MSBuildThisFileDirectory)../pkgs</RestorePackagesPath>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Biz.Bizadm.MCP.ToolKit" Version="<버전>" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.14" />
  </ItemGroup>
</Project>
```

     `nuget.config`(같은 폴더):

```
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="../feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="Biz.Bizadm.MCP.ToolKit" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

     `Program.cs`:

```
using Biz.Bizadm.MCP.ToolKit.CodeSemantic;
using Biz.Bizadm.MCP.ToolKit.Tools.CodeSemantic;
using Microsoft.Extensions.DependencyInjection;

string solution = args[0];
ServiceCollection services = new();
services.AddMcpServer().WithCodeSemanticTools(o => o.Roots.Add(new CodeSemanticRoot { Name = "r", SolutionPath = solution }));
using ServiceProvider provider = services.BuildServiceProvider();
CodeSemanticTools tools = new(provider);
Console.WriteLine(await tools.FindReferences("r", "P/C.cs", 5, name: "M"));
```

  5. 샘플 솔루션을 `<작업>/sol`에 만든다. `S.slnx`: `<Solution>` 아래 `<Project Path="P/P.csproj" />`. `P/P.csproj`: `Microsoft.NET.Sdk`, `<TargetFramework>net10.0</TargetFramework>`. `P/C.cs`: `namespace P;`, 빈 줄, `public class C`, `{`, `    public void M() { }`(5줄), `    public void N() { M(); }`(6줄), `}`. `dotnet restore <작업>/sol/S.slnx`로 복원한다.
  6. `<작업>/host`에서 `dotnet build -c Release`.
  7. `dotnet <작업>/host/bin/Release/net10.0/Host.dll <작업의 절대 경로>/sol/S.slnx`
  8. `<작업>/host`에서 `dotnet publish -c Release -o <작업>/pub`(프레임워크 종속, 기본)
  9. 작업 폴더가 아닌 다른 폴더(예: 파일 시스템 루트)에서 `dotnet <작업>/pub/Host.dll <작업의 절대 경로>/sol/S.slnx`
  10. 끝나면 `<작업>`을 지운다.
- 절차 R(`ReadMe.md` 읽기): `ReadMe.md`에서 `단계 1` 표의 소제목을 찾아 그 아래 항목마다 "찾을 글"이 한 줄에 모두 들어 있는지 눈으로 확인한다(예: `Select-String`으로 줄을 찾아 읽는다).

### 공통 시험 입력

- 없음. 절차 D가 만드는 호스트·샘플 솔루션이 입력이다.

### 검증 방법 표

종류는 `R02-A37`이 직접 실행 절차(자동 시험이 아님), `R02-A38`이 문서 확인이다. 둘 다 결과를 `V02_03` 보고서에 적는다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R02-A37` | 직접 실행 절차 | 절차 D | `T02_01`·`T02_02`가 끝남. .NET SDK(11.0.100), 호스트 복원에 쓸 nuget.org 접속. 같은 버전의 옛 ToolKit이 있는 전역 패키지 폴더와 상관없게 4번의 `RestorePackagesPath`를 두고, nuget.org의 같은 버전과 상관없게 4번의 `nuget.config`가 이 패키지를 `local`에서만 받게 매핑한다 | 절차 D의 1~9 | 1·2에서 빌드 경고 0·오류 0, 패키지 생성. 3에서 `.nuspec`의 `Microsoft.CodeAnalysis.Workspaces.MSBuild` 의존성이 `include="All"`. 6 뒤 `<작업>/host/bin/Release/net10.0`에 `BuildHost-net472`와 `BuildHost-netcore` 폴더가 있다. 7의 출력이 예외 없이 끝나고 JSON 하나로 `"total":1`을 담으며 `"files"`에 `P/C.cs`가 있다(6줄 `M();` 한 곳). 8 뒤 `<작업>/pub`에 같은 두 폴더가 있다. 9의 출력이 7과 같고 예외가 없다 |
| `R02-A38` | 문서 확인 | 절차 R | 단계 1이 끝남 | `ReadMe.md`의 새 소제목 아래 항목 다섯을 읽는다 | 단계 1 표의 다섯 항목이 각각 한 줄에 "찾을 글"을 모두 담고 있다: `PATH`·`dotnet`이 든 줄, `.NET SDK`가 든 줄, `IncludeAllContentForSelfExtract=true`가 든 줄, `서비스 계정`·`PATH`·`dotnet`·`미확인`이 든 줄, `SDK`·`설치되지 않은`·`미확인`이 든 줄. 적지 않은 새 동작 주장이 없다 |

## 원칙 점검

- 적용 규칙: `workflow/spec-driven.md`(승인된 `R02-R28`·`R02-R29`만 다룸, 커밋·push는 사용자 승인 뒤), `workflow/repository-content.md`(`ReadMe.md`에 개인 경로·계정 이름·내부 주소를 적지 않음, 작업 폴더는 저장소 밖 임시 폴더), `dotnet/nuget-pack.md`(`dotnet build <대상> -c Release --no-incremental` 다음 `dotnet pack <대상> -c Release --no-build`, 로컬 폴더에만 만들고 서버에 올리지 않음), `dotnet/nuget-package-selection.md`(새 패키지 없음, 호스트가 쓰는 `Microsoft.Extensions.DependencyInjection` 10.0.14는 저장소 `Directory.Packages.props`와 같은 버전), `git/commit-message.md`(`docs: [code-analysis/T02_03] #10 ...`), `git/github-issue.md`(일감 #10), `shell/powershell-windows.md`(명령 실행 방식), 전역 `mcp-verification.md`(검증 경로 "직접 실행·문서 확인, 실제 MCP 호출 아님"을 보고서에 적음). `workflow/code-naming.md`·`workflow/ownership-design.md`는 이 태스크가 코드를 쓰지 않아 해당 없음. `portable-python.md`는 Python을 쓰지 않아 해당 없음.
- 충돌: 없음.
