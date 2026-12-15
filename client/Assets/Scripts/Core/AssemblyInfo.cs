using System.Runtime.CompilerServices;

// BuildItVR.Core 的写入口（ReportPartPlaced / ReportSeatConfirmed / ReportPartRemoved 等，
// 架构 §2.3 规则 4 / §5.8）一律 internal：交互层（同程序集）与测试程序集可用，
// UI / Net 程序集无法写状态，只能走 public 的 RequestReset() 等请求入口。
// 只暴露给测试程序集，不向 Assembly-CSharp（UI / Editor）开放。
[assembly: InternalsVisibleTo("BuildItVR.Tests.EditMode")]
[assembly: InternalsVisibleTo("BuildItVR.Tests.PlayMode")]
