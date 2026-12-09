---
출처: R01-R1, R01-R2, R01-R4, R01-R5, R01-R6, R01-R7, R01-R8, R01-R9, R01-R10, R01-R11, R01-R12, D01_01, D01_02
상태: 진행
태스크 검토: 끝남(2회차, 2026-12-09)
구현 후 검토: 끝남(2회차, 2026-12-09)
---

# T01_01 파티션 확장 Tool 구현

## 읽을 것

- 요구사항: `R01-R1`, `R01-R2`, `R01-R4`~`R01-R12` (`R01-R3`은 폐기라 구현하지 않는다)
- 수용 기준: `R01-A1`~`R01-A5`, `R01-A7`~`R01-A16` (`R01-A6`은 폐기)
- 결정: `D01_01`, `D01_02`
- 계약: `C01-E1`, `C01-I1`
- 스펙 `R01`의 "전제" 절(오류 문구와 반환 모양의 출처, 권한 전제)

## 고칠 파일

- `src/Biz.Bizadm.MCP.ToolKit/Models/Storage/ExtendPartitionResult.cs`(새 파일): 반환 모델(`C01-E1`)
- `src/Biz.Bizadm.MCP.ToolKit/Tools/StorageTools.cs`: `extend_partition` Tool(`ExtendPartition`)과 볼륨을 못 찾으면 null을 돌려주는 도우미 추가
- `tests/Biz.Bizadm.MCP.ToolKit.Tests/StorageToolsTests.cs`: 입력·대상·비Windows·등록·힌트·스키마·직렬화 테스트 추가, `WithTools_RegistersStorageTools`의 이름 목록에 `extend_partition` 추가
- `ReadMe.md`: 제공 Tool 표의 Windows 저장소 공간 개수 11→12, `format_volume` 절 뒤에 `extend_partition` 절
- `docs/feature/storage/R01_파티션_확장/R01_파티션_확장.md`: 검증 뒤 요구사항 상태·수용 기준 "최신 검증"·"지금 동작"·번호 대장(4절 문서 맞춤)
- `docs/feature/storage/R01_파티션_확장/C01_계약.md`: 검증 뒤 항목 상태와 "코드" 칸
- `docs/feature/storage/R01_파티션_확장/D01_01_파티션_확장_범위.md`, `D01_02_파티션_확장_Tool_모양.md`: "코드" 절
- `docs/feature/storage/R01_파티션_확장/V01_01_파티션_확장_Tool_구현.html`(새 파일): 검증 보고서

Tool 등록은 따로 고칠 곳이 없다. 이 저장소에서 `StorageTools`를 등록하는 코드는 없고(`WithTools<StorageTools>()`는 `ReadMe.md` 사용 예와 테스트에만 나온다), `[McpServerTool]`이 붙은 메서드는 `WithTools<StorageTools>()`로 함께 등록된다(`R01-R10`).

## 할 일

### 단계 1: 반환 모델 (`C01-E1`, `R01-R2`)
- `ExtendPartitionResult` 레코드를 `PartitionInfo`·`VolumeInfo`와 같은 폴더·같은 XML 문서 주석 모양으로 만든다. 속성은 `Partition`(`PartitionInfo`)과 `Volume`(`VolumeInfo?`)이다.
- `Volume`은 null이어도 JSON에 키가 들어가야 하므로 `PartitionInfo.DriveLetter`처럼 `[property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]`를 붙이고, 출력 스키마가 모든 속성을 required로 둔다는 `remarks`도 같은 문구로 적는다.

확인: `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`가 경고 없이 끝 코드 0

### 단계 2: `extend_partition` Tool (`C01-I1`, `R01-R1`, `R01-R4`~`R01-R11`)
- `StorageTools`에 `ExtendPartition`을 `FormatVolume` 뒤에 만든다.
  - 특성: `[McpServerTool(Name = "extend_partition", UseStructuredContent = true, ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false)]`(`R01-R10`)
  - `[Description]`: `resize_virtual_disk`로 가상 디스크를 늘린 뒤 늘어난 공간을 파티션에 반영할 때 쓴다는 것(`R01-R11`), 파티션을 지원 최대 크기까지 늘린다는 것, 대상은 가상 디스크 `friendlyName` 또는 `uniqueId` 중 하나와 `partitionNumber`라는 것, 늘릴 수 없으면 Windows가 낸 오류를 반환한다는 것, Windows가 아니면 오류를 반환한다는 것을 적는다. 설명 문구는 `ReadMe.md` 절의 설명과 같게 한다(단계 4).
  - 매개변수(`C01-I1` 입력): `uint partitionNumber`(필수, `FormatVolume`처럼 첫 번째), `string? friendlyName = null`, `string? uniqueId = null`. 각 `[Description]`은 `FormatVolume`의 같은 이름 매개변수 문구를 따른다. `confirm`, `timeoutSeconds`, `CancellationToken`, 크기 인자는 두지 않는다.
- 본문:
  1. `EnsureWindows()`, `EnsureExactlyOne(friendlyName, uniqueId)`를 부르고, `partitionNumber == 0`이면 `McpException("partitionNumber must be greater than 0")`을 던진다. 이 검사는 가상 디스크를 찾기 전에 끝낸다(`R01-R4`, `R01-R7`).
  2. `WithVirtualDiskDisk(friendlyName, uniqueId, "extend a partition on", ...)` 안에서 `using CimInstance partition = FindPartition(session, disk, partitionNumber)`로 파티션을 찾는다. 대상 오류 문구(`R01-R5`)와 Windows 오류 접두어 `Failed to extend a partition on virtual disk: `(`R01-R6`)는 이 도우미들이 내며, 문구가 `C01-I1` 오류 표와 같은지는 단계 3의 테스트와 단계 5의 실제 호출이 확인한다.
  3. 파티션에 `GetSupportedSize`를 `Invoke`로 부르고(`timeoutSeconds` 0, `CancellationToken.None`), 출력 `SizeMax`(`UInt64`)를 읽는다.
  4. `Size`(`CimType.UInt64`)에 그 `SizeMax`를 넣어 `Resize`를 `Invoke`로 부른다. 지원 최대 크기와 현재 크기를 비교하거나 `SizeMax`를 가공하지 않는다(`R01-R1`, `D01_02`). 이 두 메서드는 저장소 job을 돌려주지 않는다(`R01` 전제).
  5. 파티션과 볼륨을 다시 조회한다: `session.GetInstance(StorageNamespace, partition)`로 파티션을 `ToPartitionInfo`로 바꾸고, 볼륨은 `MSFT_PartitionToVolume`을 새로 열거해 `ToVolumeInfo`로 바꾼다. 볼륨이 없으면 `Volume`은 null이다(`R01-R2`).
  6. `new ExtendPartitionResult(partitionInfo, volumeInfoOrNull)`을 반환한다.
- 볼륨을 못 찾으면 null을 돌려주는 `TryFindVolume`을 만든다. 기존 `FindVolume`은 `TryFindVolume`을 불러 null이면 지금과 같은 `has no volume` 예외를 던지게 하며, `format_volume`의 동작은 바꾸지 않는다.
- 크기만 바꾼다: 위 3·4번 말고 파티션·디스크·볼륨을 바꾸는 호출을 하지 않는다(`R01-R8`, `R01-R9`).

확인: `dotnet build Biz.Bizadm.MCP.ToolKit.slnx`가 경고 없이 끝 코드 0

### 단계 3: 단위 테스트 (`R01-A5`, `R01-A7`, `R01-A8`, `R01-A10`, `R01-A13`, `R01-A14`)
- `StorageToolsTests`에 아래 검증 방법 표의 단위 테스트 메서드를 만든다. 기존 테스트와 같이 Windows에서만 도는 것은 `[OSCondition(OperatingSystems.Windows)]`, 비Windows용은 `[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]`를 붙인다.
- 실제 디스크의 파티션을 늘릴 수 있는 호출은 테스트에 두지 않는다. 테스트는 입력 오류와 대상을 못 찾는 경우(없는 가상 디스크 이름, 있을 수 없는 파티션 번호 `uint.MaxValue`)만 부른다.
- `WithTools_RegistersStorageTools`의 이름 목록에 `extend_partition`을 더한다.

확인: `dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj`가 실패 0으로 끝 코드 0

### 단계 4: README (`R01-R12`)
- 제공 Tool 표의 Windows 저장소 공간 줄(Tool 수 칸 `11`)을 `12`로 바꾼다.
- `format_volume` 절의 파라미터 표 뒤, `### AgentResource 문서` 앞에 `extend_partition` 절(`#### ` 제목)을 더한다. 다른 Tool 절과 같은 모양이다: 설명(단계 2의 `[Description]`과 같은 문장), 힌트 줄 `- 힌트: 쓰기 · 멱등`, 반환 줄(`ExtendPartitionResult`, structured content), 파라미터 표(`partitionNumber` 필수 ✓, `friendlyName`, `uniqueId`; 설명은 단계 2의 `[Description]`과 같게).
- 다른 Tool의 설명과 개수는 고치지 않는다.

확인: 아래 검증 방법의 절차 F

### 단계 5: 검증과 문서 맞춤
- 검증 방법 표대로 확인하고 `V01_01_파티션_확장_Tool_구현.html`에 적는다. 통과한 기준의 "최신 검증", 요구사항·계약 항목 상태, `C01`의 "코드" 칸, `D01_01`·`D01_02`의 "코드" 절, 스펙 "지금 동작", 이 태스크 상태, 번호 대장을 맞춘다(spec-driven 4절).

확인: 일관성 점검(`workflow/spec-driven-documents.md`)에서 어긋남 없음

## 위험

1. **권한 전제는 미확인인 채 진행한다.** (가) "Bizadm MCP 서버 프로세스가 파티션 지원 크기 조회와 크기 변경에 필요한 권한으로 돈다"는 `R01` 전제를 미확인인 채 진행하기로 사용자가 정했다(2026-12-09). (나) 사용자에게 보인 근거: 같은 MCP 서버로 `create_virtual_disk`, `initialize_disk`, `create_partition`, `format_volume`, `resize_virtual_disk`가 모두 성공했고, 파티션 만들기와 크기 변경은 같은 종류의 저장소 관리 권한이 필요하다는 것이다. 이는 권한이 있다는 직접 확인이 아니다. 관리자가 아닌 셸에서 `Get-PartitionSupportedSize`가 CIM 접근 오류로 실패하는 것은 2026-12-09 실행으로 확인했다(`R01` 전제). (다) 알아채는 방법: 구현 뒤 `R01-A1`의 실제 호출에서 권한이 모자라면 `Failed to extend a partition on virtual disk: ` 뒤에 접근을 쓸 수 없다는 Windows 설명이 붙은 오류가 나고, `R01-A1`이 미달로 드러난다.
2. **실제 호출 검증은 새 버전이 배포된 서버가 있어야 한다.** Bizadm MCP 서버는 이 저장소가 아니라 `Biz.Bizadm.MCP.Server` 저장소의 별도 프로그램이며, ToolKit을 NuGet 패키지 `1.8.0`으로 받아 `WithTools<StorageTools>()`로 등록한다(서버 저장소의 `Directory.Packages.props`와 `Program.cs`를 2026-12-09에 읽어 확인). 이 저장소의 마지막 버전 올림도 `1.8.0`이고(`build: 버전 1.8.0`), 같은 날 도구 검색에서 `extend_partition`은 나오지 않았다. 새 Tool을 실제로 부르려면 (1) 이 저장소에서 버전 올림·패키징·배포 (2) 서버 저장소에서 패키지 버전 갱신과 게시 (3) 서버 서비스 교체·재시작이 필요해 보이나, 버전 올림은 이 스펙 범위 밖이고(`D01_01`) 서버는 다른 저장소다. (1)~(3)이 어떻게 가능한지, 서비스 교체에 필요한 권한이 무엇인지는 확인하지 못했다(작성 시점의 에이전트 셸은 관리자가 아니다). 그래서 실제 호출로 판정하는 기준(`R01-A1`~`R01-A4`, `R01-A8`의 일부, `R01-A9`, `R01-A11`, `R01-A12`, `R01-A16`)은 서버가 배포되기 전에는 검증 때 미확인으로 남는다. 이 저장소의 `StorageTools`를 코드에서 직접 부르거나 서버를 따로 띄워 얻은 결과로 대신 판정하지 않는다(전역 `mcp-verification.md`).
3. **Windows 거절 메시지의 거절 사유 포함 여부는 정하지 않았다.** 오류 메시지에 `Size Not Supported` 같은 사유 문구가 들어가는지는 `C01-I1`이 정하지 않았고 이 태스크도 정하지 않는다. 검증 때 실제 메시지 전문을 보고서에 남긴다(`R01-A9`, `R01-A16`).
4. **확장 직후 볼륨 크기가 옛 값일 수 있는지는 확인하지 못했다.** 구현은 크기 변경 뒤 파티션과 볼륨을 다시 조회한 값을 돌려준다. 볼륨 크기가 아직 갱신되지 않아 `R01-A2`~`R01-A4`가 어긋나면 구현 결함인지 문서가 정하지 않은 동작인지 3절 3번대로 나눠 처리한다. 이 태스크에서 기다리기·재시도를 정하지 않는다.
5. **크기 변경이 성공한 뒤 다시 조회가 실패하면** 시스템은 `R01-R6`대로 오류를 돌려주지만 파티션은 이미 늘어나 있다. 일어나는지 확인하지 못했다.
6. **Windows 동작 근거는 사용자가 한 진단 한 번이다.** 같은 파티션에 다시 부르면 Windows가 거절한다는 것(`R01-A9`, `R01-A16`의 시험 방법)은 2026-12-09 사용자가 알려 준 진단 결과(`D01_02` 전제, Windows 10.0.26300, 가상 디스크 3,221,225,472B, 논리 섹터 4,096B)에 기댄다. 다른 크기·다른 Windows 빌드에서 같은지는 확인하지 못했다. 이 방법으로 거절이 나지 않고 성공하면 그 사실과 크기를 보고서에 남기고 `R01-A9`·`R01-A16`은 미확인으로 둔다.
7. **분리된 가상 디스크와 같은 이름의 가상 디스크 둘은 시험 방법이 미확인이다.** `Disconnect-VirtualDisk`로 분리하면 `Virtual disk '...' has no disk; it may be detached` 오류가 나는지, 같은 이름의 가상 디스크를 둘 만들 수 있는지는 확인하지 못했다. 안 되면 `R01-A8`의 해당 줄을 미확인으로 두고 실제로 나온 메시지를 보고서에 적는다.
8. **비Windows 시험은 이 PC에서 할 수 없다.** `R01-A10`의 테스트는 Windows가 아닌 OS에서만 돈다. 2026-12-09 확인: Windows용 WSL에 설치된 Linux 배포판이 없고 `docker` 명령도 없다. 그래서 이 PC에서는 건너뜀으로 끝나 미확인이다.
9. **테스트와 시험 디스크가 사용자 디스크를 늘리지 않게 한다.** 단위 테스트는 존재하지 않는 파티션 번호나 가상 디스크 이름만 부른다. 실제 확장은 이름이 `zz-t0101-`로 시작하는 시험 가상 디스크에서만 하고, 다른 가상 디스크는 만들거나 지우지 않는다.

## 검증 방법

### 절차 U: 단위 테스트 실행

`dotnet test tests/Biz.Bizadm.MCP.ToolKit.Tests/Biz.Bizadm.MCP.ToolKit.Tests.csproj --filter "FullyQualifiedName~StorageToolsTests"`

2026-12-09 구현 전 코드로 이 명령을 돌려 `통과 89, 건너뜀 11(비Windows 테스트), 실패 0`을 확인했다. 전체 테스트(`--filter` 없음)는 `통과 716, 건너뜀 11, 실패 0`이었다. 이 SDK(11.0.100)의 `dotnet test`는 `--project`를 받지 않으므로 프로젝트 경로를 그대로 쓴다.

### 절차 N: 실제 MCP 호출로 하는 확장 시험 (NTFS 시험 디스크)

`<풀>`은 `list_storage_pools`에서 Primordial이 아닌 풀의 `friendlyName`이다. `d`는 디스크 번호, `P`는 파티션 번호, `<L>`은 드라이브 문자다. "관리자 PowerShell"은 사용자가 연 관리자 권한 PowerShell이다. 에이전트의 셸은 관리자가 아니고, 이 셸에서 `Get-Partition`과 `Get-Volume`은 되지만 `Get-PartitionSupportedSize`는 CIM 접근 오류로 실패했다(2026-12-09 실행).

1. `create_virtual_disk`(`friendlyName=zz-t0101-ntfs`, `storagePoolFriendlyName=<풀>`, `size=1073741824`, `provisioningType=Thin`, `resiliencySettingName=Simple`). 반환 `size`를 `D0`으로 적는다.
2. `initialize_disk`(`friendlyName=zz-t0101-ntfs`, `partitionStyle=GPT`, `confirm=true`)
3. `create_partition`(`friendlyName=zz-t0101-ntfs`, `useMaximumSize=true`). 반환 `diskNumber`(`d`), `partitionNumber`(`P`), `driveLetter`(`<L>`), `size`(`P0`)를 적는다.
4. `format_volume`(`friendlyName=zz-t0101-ntfs`, `partitionNumber=P`, `fileSystem=NTFS`, `confirm=true`). 반환 `size`를 `V0`으로 적는다.
5. 관리자 PowerShell에서 시험 파일을 쓰고 값을 적는다.
   ```powershell
   New-Item -ItemType Directory -Path "<L>:\t0101" | Out-Null
   Set-Content -Path "<L>:\t0101\a.txt" -Value "t0101-sample"
   (Get-FileHash -Path "<L>:\t0101\a.txt").Hash          # H0
   Get-Partition -DiskNumber d | Select-Object PartitionNumber, Offset, Size   # B0
   ```
6. `resize_virtual_disk`(`friendlyName=zz-t0101-ntfs`, `size=D0의 2배`). 반환 `size`를 `D1`로 적는다.
7. 관리자 PowerShell에서 `Get-PartitionSupportedSize -DiskNumber d -PartitionNumber P`를 부르고 `SizeMax`를 `S`로 적는다.
8. `extend_partition`(`friendlyName=zz-t0101-ntfs`, `partitionNumber=P`). 오류 없이 끝나면 반환의 `partition.size`를 `Ep`, `volume.size`를 `Ev`로 적는다.
9. PowerShell에서 값을 읽는다.
   ```powershell
   Get-Partition -DiskNumber d | Select-Object PartitionNumber, Offset, Size   # B1
   (Get-Volume -DriveLetter <L>).Size                                          # V1
   (Get-FileHash -Path "<L>:\t0101\a.txt").Hash                                # H1
   Get-Content -Path "<L>:\t0101\a.txt"                                        # C1
   ```
   `get_virtual_disk`(`friendlyName=zz-t0101-ntfs`)의 `size`를 `D2`로 적는다.
10. `extend_partition`을 8번과 같은 인자로 한 번 더 부른다. 오류 메시지 전문을 `M2`로 적는다.
11. `Get-Partition -DiskNumber d | Select-Object PartitionNumber, Offset, Size`를 다시 읽어 `B2`로 적는다.
12. 관리자 PowerShell에서 `Disconnect-VirtualDisk -FriendlyName zz-t0101-ntfs`. `extend_partition`(`friendlyName=zz-t0101-ntfs`, `partitionNumber=P`)의 오류 메시지를 `M3`으로 적는다. 이어 `Connect-VirtualDisk -FriendlyName zz-t0101-ntfs`.
13. `create_virtual_disk`를 1번과 같은 인자(같은 이름)로 한 번 더 부른다. 만들어지면 `extend_partition`(`friendlyName=zz-t0101-ntfs`, `partitionNumber=P`)의 오류 메시지를 `M4`로 적는다. 만들어지지 않으면 그 오류 메시지를 적는다.
14. 정리: `list_virtual_disks`로 이름이 `zz-t0101-`로 시작하는 가상 디스크의 `uniqueId`를 찾아 `remove_virtual_disk`(`uniqueId`, `confirm=true`)로 지운다(이름이 겹쳐 있을 수 있어 `uniqueId`로 지운다). 이름이 `zz-t0101-`로 시작하지 않는 가상 디스크는 지우지 않는다.

### 절차 R: ReFS 시험 디스크

절차 N의 1~4번을 `friendlyName=zz-t0101-refs`, 4번의 `fileSystem=ReFS`로 하고(5번 시험 파일 쓰기는 하지 않는다), 6번(`resize_virtual_disk`), 8번(`extend_partition`)을 같은 이름으로 한다. 8번의 `Ev`와 9번의 `V1`(`Get-Volume -DriveLetter <L>`의 `Size`)을 적고 14번처럼 지운다.

### 절차 F: README 확인

PowerShell에서 저장소 루트로 간 뒤 다음을 실행한다(작은따옴표 안의 백틱은 글자 그대로다).

```powershell
Select-String -Path ReadMe.md -SimpleMatch '| Windows 저장소 공간 | `Tools.StorageTools` | `WithTools<StorageTools>()` | 12 |'   # 1
Select-String -Path ReadMe.md -SimpleMatch '#### `extend_partition`'                                                          # 2
Select-String -Path ReadMe.md -SimpleMatch '- 반환: `ExtendPartitionResult` (structured content)'                              # 3
(Select-String -Path src/Biz.Bizadm.MCP.ToolKit/Tools/StorageTools.cs -SimpleMatch '[McpServerTool(').Count                     # 4
```

5. `ReadMe.md`에서 2번이 찾은 줄부터 다음 `### ` 제목 앞까지를 읽는다.

### 검증 방법 표

실제 호출(절차 N·R) 줄의 전제는 모두 다음과 같다: 이 태스크의 구현이 든 ToolKit으로 다시 배포된 Bizadm MCP 서버(`mcp__Bizadm_MCP__extend_partition`이 도구 검색에 보인다), 시험 가상 디스크 생성·삭제에 대한 사용자 승인, 사용자가 연 관리자 PowerShell. 지금 환경에는 새 버전이 배포되어 있지 않다(위험 2번). `R01-A6`은 폐기라 표에 없다.

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R01-A1` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제 | 절차 N의 1~8번. 6번과 8번 사이에는 읽기만 한다 | 8번이 오류 없이 끝나고 `Ep`가 `P0`보다 크며 `Ep`가 7번의 `S`와 같다 |
| `R01-A2` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition`(NTFS) | 실제 호출 줄의 공통 전제 | 절차 N의 1~9번 | 9번의 `V1`이 4번의 `V0`보다 크다 |
| `R01-A3` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition`(ReFS) | 실제 호출 줄의 공통 전제 | 절차 R | `V1`이 `V0`보다 크다 |
| `R01-A4` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제 | 절차 N의 1~9번 | 8번의 `Ep`가 9번 `B1`에서 파티션 `P`의 `Size`와 같고, 8번의 `Ev`가 9번의 `V1`과 같다 |
| `R01-A5` | 단위 테스트 | `StorageToolsTests#ExtendPartition_NullVolume_SerializesVolumeKeyAsNull` | 없음 | 절차 U | `volume`이 null인 `ExtendPartitionResult`를 `McpJsonUtilities.DefaultOptions`로 직렬화하면 `volume` 키가 있고 값이 JSON null이며, `extend_partition` 출력 스키마의 required 이름이 모두 직렬화 결과에 있고 required에 `partition`·`volume`이 있다. 통과 |
| `R01-A7` | 단위 테스트 | `StorageToolsTests#ExtendPartition_NotExactlyOneInput_Throws`(`DataRow` `(null, null)`, `(" ", "")`, `("a", "b")`), `#ExtendPartition_ZeroPartitionNumber_ThrowsBeforeLookup`, `#ExtendPartition_MultipleInputErrors_ThrowsOneOfThem` | Windows | 절차 U | 첫 테스트: `partitionNumber=2`로 불러 메시지가 `Specify exactly one of friendlyName or uniqueId`. 둘째: `friendlyName`은 임의 GUID, `partitionNumber=0`이어서 메시지가 `partitionNumber must be greater than 0`이고 `Virtual disk not found`가 아니다. 셋째: `friendlyName`·`uniqueId` 없음과 `partitionNumber=0`을 함께 주면 메시지가 앞 두 문구 가운데 하나다. 모두 `McpException`으로 통과 |
| `R01-A8` | 단위 테스트 | `StorageToolsTests#ExtendPartition_VirtualDiskNotFound_Throws`, `#ExtendPartition_PartitionNotFound_Throws` | Windows. 둘째는 `DetachedReason`이 `None`인 가상 디스크가 하나 이상 있어야 하며, 없으면 `Assert.Inconclusive`(미확인) | 절차 U | 첫 테스트: 임의 GUID를 `friendlyName`으로, 또 `uniqueId`로 불러 메시지가 `Virtual disk not found: <그 GUID>`와 같다. 둘째: `ListStoragePools`·`ListVirtualDisks`로 찾은 첫 연결된 가상 디스크의 `uniqueId`와 `partitionNumber=uint.MaxValue`로 불러 메시지가 `Partition 4294967295 not found on disk `로 시작한다. 통과 |
| `R01-A8` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제, 위험 7번 | 절차 N의 1~4번, 12번, 13번 | 12번의 `M3`이 `Virtual disk 'zz-t0101-ntfs' has no disk; it may be detached`이고, 13번의 `M4`가 `Multiple virtual disks match friendlyName 'zz-t0101-ntfs'; use uniqueId`다. 12번에서 분리되지 않거나 13번에서 같은 이름의 가상 디스크가 만들어지지 않으면 그 메시지만 보고서에 적고 그 줄은 미확인 |
| `R01-A9` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제, 위험 6번 | 절차 N의 1~10번 | 10번이 오류로 끝나고 반환된 확장 결과가 없다. `M2`가 `Failed to extend a partition on virtual disk: `로 시작하고 그 뒤에 Windows가 준 글이 비어 있지 않게 이어진다(`(code <n>)`로 끝나는 모양도 같은 줄이다). `M2` 전문을 보고서에 적는다 |
| `R01-A10` | 단위 테스트 | `StorageToolsTests#ExtendPartition_NonWindows_Throws` | Windows가 아닌 OS에서 `dotnet test`를 돌릴 수 있는 환경. 지금 환경(Windows)에는 없다(위험 8번) | 절차 U를 그 OS에서 실행 | 메시지가 `Storage pools are only supported on Windows`인 `McpException`. 통과. Windows에서는 건너뜀이라 미확인 |
| `R01-A11` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제 | 절차 N의 1~9번 | 9번의 `D2`가 6번의 `D1`과 같고, 9번 `B1`에서 `P`가 아닌 파티션의 `Offset`·`Size`가 5번 `B0`의 같은 파티션과 같다 |
| `R01-A12` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제 | 절차 N의 1~9번 | 9번의 `H1`이 5번의 `H0`과 같고 `C1`이 `t0101-sample`이다 |
| `R01-A13` | 단위 테스트 | `StorageToolsTests#WithTools_RegistersStorageTools`, `#ExtendPartition_HintsAndInputSchema_MatchContract` | 없음. 이 줄이 보는 서버는 테스트 안에서 `AddMcpServer().WithTools<StorageTools>()`로 만든 서버다(`R01-R10`). | 절차 U | 이름 목록에 `extend_partition`이 있다. `ReadOnlyHint` false·`DestructiveHint` false·`IdempotentHint` true·`OpenWorldHint` false이다. 입력 스키마 `properties`의 이름이 `friendlyName`, `uniqueId`, `partitionNumber` 셋뿐이고 `required`가 `partitionNumber`뿐이다. 통과. 배포된 Bizadm MCP 서버의 Tool 목록은 이 줄로 판정하지 않으며 `R01-A13`의 통과·미달에 넣지 않는다. 그 서버에서 보이는지는 실제 호출 줄의 공통 전제(도구 검색에 보인다)로 확인한다. |
| `R01-A14` | 단위 테스트 | `StorageToolsTests#ExtendPartition_Description_MentionsResizeVirtualDisk` | 없음 | 절차 U | `extend_partition`의 `ProtocolTool.Description`에 `resize_virtual_disk`가 들어 있다. 통과 |
| `R01-A15` | 실행 | `ReadMe.md`, `src/Biz.Bizadm.MCP.ToolKit/Tools/StorageTools.cs` | 단계 4 완료 | 절차 F | 1·2·3번이 각 1건. 4번이 `12`. 5번에서 읽은 절에 설명, `- 힌트: 쓰기 · 멱등`, 파라미터 표 세 줄(`partitionNumber`는 필수 ✓)이 있고, 설명에 `resize_virtual_disk`가 들어 있다 |
| `R01-A16` | 직접 호출(검증 경로: 실제 MCP 호출) | `mcp__Bizadm_MCP__extend_partition` | 실제 호출 줄의 공통 전제, 위험 6번 | 절차 N의 1~11번 | 10번이 오류로 끝나 확장 결과가 반환되지 않고 오류 메시지가 `R01-A9`와 같은 모양이며, 11번 `B2`에서 `P`의 `Size`가 9번 `B1`의 같은 값과 같다 |

## 원칙 점검

- 적용 규칙: `workflow/spec-driven.md`(승인된 `R01-R1`·`R01-R2`·`R01-R4`~`R01-R12`만 구현, 커밋·push는 승인 뒤), `workflow/code-naming.md`(영어 식별자·테스트 이름, 규칙·검토를 이유로 드는 주석 없음), `workflow/ownership-design.md`(`CimInstance`·`CimSession`은 `using`, 반환 모델은 `record`), `git/github-issue.md`(커밋에 `#8` 참조, 종결은 반영 뒤), `git/commit-message.md`(`feat: [storage/T01_01] #8 ...`), `workflow/repository-content.md`(문서와 README에 저장소 기준 상대 경로만, 개인 PC 경로·계정 없음), `dotnet/project-creation.md`(기존 MSTest 프로젝트, 새 프로젝트 없음), `shell/powershell-windows.md`(검증 명령은 PowerShell 문법), 전역 `mcp-verification.md`(실제 호출 줄은 실제 `mcp__Bizadm_MCP__` 호출로만 판정, 직접 호출 결과로 대신하지 않음)
- 충돌: `workflow/ownership-design.md`의 "예상할 수 있는 실패는 반환값으로" 대신 이 Tool은 `McpException`을 던진다. 저장소의 모든 스토리지 Tool이 그렇게 오류를 내고 `C01-I1` 오류 표가 그 메시지를 정하므로 저장소 관례를 따른다. `dotnet/nuget-pack.md`는 패키징을 하지 않아 해당 없음.
