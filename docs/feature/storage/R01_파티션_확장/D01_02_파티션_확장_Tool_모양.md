---
상태: 유효
---

# D01_02 파티션 확장 Tool 모양

## 상황

파티션 확장 Tool의 대상 지정 방식, 늘릴 공간이 없을 때의 처리, 반환, 확인 인자(`confirm`)를 둘지 정해야 했다. 관련 항목: `R01-R1`, `R01-R2`, `R01-R6`, `C01-I1`, `C01-E1`.

## 전제

| 전제 | 출처 | 확인 |
| --- | --- | --- |
| 저장소 공간 가상 디스크에는 보통 파티션이 둘(1번 Reserved, 늘릴 것은 2번 Basic) 있다 | learn.microsoft.com "Manage volumes in Azure Local and Windows Server"(`windows-server/storage/storage-spaces/manage-volumes`) "Step 2 – Expand the partition". 2026-12-09 `Get-Partition` 실행: 이 PC의 저장소 공간 가상 디스크 9개(디스크 7~15)가 모두 1번 Reserved, 2번 Basic | 읽음, 실행 |
| 파티션의 지원 최대 크기는 현재 파티션 바로 뒤의 빈 영역 크기를 더해 정해진다 | learn.microsoft.com "GetSupportedSize method of the MSFT_Partition class"(`windows-hardware/drivers/storage/msft-partition-getsupportedsizes`) Remarks | 읽음 |
| `Resize-VirtualDisk` 직후 `Update-Disk` 없이도 지원 최대 크기가 늘어난 공간을 보인다 | 2026-12-09 사용자가 관리자 PowerShell로 실행해 알려 준 결과: 임시 Thin 가상 디스크(실제 1,610,612,736B, ReFS)를 `Resize-VirtualDisk`로 3,221,225,472B로 늘린 뒤 `Update-Disk` 없이 `Get-PartitionSupportedSize`의 SizeMax가 3,204,427,776B로 늘어나 있었다(파티션은 1,593,769,984B 그대로) | 사용자 확인(2026-12-09) |
| MCP 스토리지 Tool 11개(`list_storage_pools`, `get_storage_pool`, `list_virtual_disks`, `get_virtual_disk`, `create_virtual_disk`, `resize_virtual_disk`, `set_virtual_disk`, `remove_virtual_disk`, `initialize_disk`, `create_partition`, `format_volume`) 가운데 볼륨 크기를 조회하는 Tool이 없다 | `ReadMe.md` 197행(제공 Tool 표, 개수 11), 311~476행(`Tools.StorageTools` 절의 Tool 목록) | 읽음 |
| 파티션을 늘리면 그 위 볼륨이 지워지지 않고 함께 넓어지며, 볼륨 확장은 볼륨을 쓰는 중에도 할 수 있다(NTFS·RAW·ReFS) | manage-volumes "Step 2"("When you expand the Partition, the associated Volume ... are resized too"). learn.microsoft.com "FSCTL_EXTEND_VOLUME"(`windows/win32/api/winioctl/ni-winioctl-fsctl_extend_volume`) Remarks | 읽음 |
| 가장 큰 크기로 새로 만든 파티션은 지원 최대 크기보다 조금 작고, 가상 디스크를 늘리지 않은 채 지원 최대 크기로 크기 변경을 부르면 Windows가 거절하며 파티션 크기는 그대로다 | 2026-12-09 사용자가 진단 스크립트를 실행해 알려 준 결과(Windows 10.0.26300, 저장소 공간 가상 디스크 3,221,225,472B, 논리 섹터 4,096B): 남은 공간을 모두 써서 만든 NTFS 파티션의 SizeMax−Size가 45,056B였고, `MSFT_Partition.Resize(Size=SizeMax)`가 `CimException: Size Not Supported`(추가 정보 "The size of the extent is less than the minimum of 1MB.")로 실패했으며 크기가 그대로였다 | 사용자 확인(2026-12-09) |
| 지원 최대 크기가 현재 크기와 같은 파티션에 같은 크기로 크기 변경을 부르면 Windows가 거절하며 파티션 크기는 그대로다 | 같은 날 사용자가 알려 준 같은 진단 결과: 세 경우 모두 현재 크기와 같은 크기로 `Resize`를 부르자 `CimException: Size Not Supported`(추가 정보 "The partition is already the requested size.")로 실패했고 크기가 그대로였다 | 사용자 확인(2026-12-09) |
| 파티션 뒤에 1MiB나 2MiB를 비워 둔 파티션은 지원 최대 크기로의 크기 변경이 성공한다 | 같은 날 사용자가 알려 준 같은 진단 결과: 뒤에 1MiB를 비워 둔 ReFS 파티션(SizeMax−Size 1,093,632B)과 2MiB를 비워 둔 NTFS 파티션(2,142,208B) 모두 `Resize(Size=SizeMax)`가 ReturnValue 0으로 성공해 SizeMax−Size가 0이 되었다 | 사용자 확인(2026-12-09) |

## 결정

- 대상은 가상 디스크(`friendlyName`과 `uniqueId` 가운데 하나)와 필수 `partitionNumber`로 정한다(`C01-I1` 입력).
- 늘릴 공간이 있는지 Tool이 따로 판단하지 않는다. 늘릴 공간이 없거나 Windows가 받아들이지 않는 크기이면 Windows가 낸 오류로 처리한다(`R01-R1`, `R01-R6`).
- 늘린 뒤의 파티션 정보와 볼륨 정보를 함께 반환한다(`R01-R2`, `C01-E1`).
- 확인 인자(`confirm`)는 받지 않는다(`C01-I1` 입력).

## 이유

- 늘릴 공간 처리: 사용자가 "근데 애초에 이걸 전제로 정하는것 자체가 이상한거 아닌가 오류를 내뱋는 대상은 시스템이지 우리가 아니잖아", "그러니까 그걸 왜 우리가 판단하냐고 애초에 시스템이 판단하겟지"라고 말했다(2026-12-09).
- 그 밖의 결정: 없음

## 버린 안

- 가상 디스크만 받는 안: 그 디스크의 Basic 파티션이 정확히 하나면 그것을 늘리고, 아니면 오류로 한다.
- 드라이브 문자로 대상을 정하는 안: 저장소 공간이 아닌 디스크(C: 등)까지 대상이 된다.
- 늘릴 공간이 없으면 크기 변경 없이 성공으로 지금 상태를 반환하는 안.
- Tool이 지원 최대 크기와 현재 크기를 비교해, 지원 최대 크기가 현재 크기보다 크지 않으면 크기 변경을 부르지 않고 공간 없음 오류를 따로 내는 안. 사용자가 오류를 내는 대상은 시스템이고 Tool이 판단할 이유가 없다고 했다("이유" 절).
- 지원 최대 크기와 현재 크기의 차이가 정해진 값(진단 뒤 사용자가 고름) 미만이면 크기 변경을 부르지 않고 공간 없음 오류를 따로 내는 안. 버린 이유는 위 안과 같다.
- 파티션 정보만 반환하는 안.
- `confirm=true`를 요구하는 안.

## 경위

- 2026-12-09: 앞 결정은 "지원 최대 크기가 현재 크기보다 크지 않으면 성공으로 돌려주지 않고 오류로 한다(`R01-R3`)"였다. 스펙 검토 1회차 지적 1(가장 큰 크기로 새로 만든 파티션도 지원 최대 크기보다 조금 작아, 가상 디스크를 늘리지 않고 부르면 이 조건을 지나 Windows가 거절하거나 아주 작게 늘 수 있다)을 처리하던 중 사용자 지시로 바꿨다. 바뀐 이유: 사용자가 오류를 내는 대상은 시스템이고 우리가 판단할 이유가 없다고 말했다("이유" 절). 이에 따라 `R01-R3`·`R01-A6`을 폐기했다.

## 코드

- `src/Biz.Bizadm.MCP.ToolKit/Tools/StorageTools.cs`의 `StorageTools.ExtendPartition`
- `src/Biz.Bizadm.MCP.ToolKit/Models/Storage/ExtendPartitionResult.cs`의 `ExtendPartitionResult`
