using System.Text.Json.Serialization;

namespace Biz.Bizadm.MCP.ToolKit.Models.Storage;

/// <summary>파티션을 늘린 결과</summary>
/// <remarks>출력 스키마가 모든 속성을 required로 두므로 nullable 속성도 null을 그대로 쓴다.</remarks>
/// <param name="Partition">늘린 뒤의 파티션 정보</param>
/// <param name="Volume">그 파티션의 볼륨 정보(늘린 뒤), 볼륨이 없으면 null</param>
public sealed record ExtendPartitionResult(
    PartitionInfo Partition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] VolumeInfo? Volume);
