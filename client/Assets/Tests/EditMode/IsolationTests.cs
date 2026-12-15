using System.Linq;
using System.Reflection;
using NUnit.Framework;
using BuildItVR.Core;
using BuildItVR.Net;

namespace BuildItVR.Tests.EditMode
{
    /// <summary>
    /// 规则层 / 旁路层程序集隔离（架构 §2.3 依赖方向硬规则、§8.3 UT-ISOLATION-01）。
    /// 「AI 不参与判定」被固化成编译期依赖方向，这里用反射把它变成可执行断言。
    ///
    /// 说明：架构 §8.3 的 UT-ISOLATION-01 还要求断言
    /// AssemblyFlowController 的写入口（ReportPartPlaced / ReportSeatConfirmed / ReportPartRemoved）
    /// 为 internal 且非 public —— 当前业务代码尚未改造（归 P3-06），本轮先只断言程序集依赖方向，
    /// 写入口可见性断言随 P3-06 代码改造一起补。
    ///
    /// 通过条件：Unity 2022.3 + Test Framework 1.1.33，程序集 BuildItVR.Tests.EditMode（Gate 3 起点）。
    /// </summary>
    public class IsolationTests
    {
        private static string[] ReferencedAssemblyNames(Assembly assembly)
        {
            return assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        }

        [Test]
        public void UT_ISOLATION_01_Net_Assembly_Does_Not_Reference_Core()
        {
            Assembly netAssembly = typeof(AIChatClient).Assembly;
            Assert.AreEqual("BuildItVR.Net", netAssembly.GetName().Name,
                "AIChatClient 必须位于 BuildItVR.Net 程序集（旁路层）");

            string[] refs = ReferencedAssemblyNames(netAssembly);
            CollectionAssert.DoesNotContain(refs, "BuildItVR.Core",
                "BuildItVR.Net 不得引用 BuildItVR.Core：旁路层不得命名状态机 / socket / 分数（PRD §1.3 AI 不参与判定）");
        }

        [Test]
        public void UT_ISOLATION_02_Core_Assembly_Does_Not_Reference_Net()
        {
            Assembly coreAssembly = typeof(AssemblyFlowController).Assembly;
            Assert.AreEqual("BuildItVR.Core", coreAssembly.GetName().Name,
                "AssemblyFlowController 必须位于 BuildItVR.Core 程序集（规则层）");

            string[] refs = ReferencedAssemblyNames(coreAssembly);
            CollectionAssert.DoesNotContain(refs, "BuildItVR.Net",
                "BuildItVR.Core 不得引用 BuildItVR.Net：规则层编译期即无法命名 AIChatClient（架构 §2.3 规则 1）");
        }

        [Test]
        public void UT_ISOLATION_03_Core_And_Net_Are_Distinct_Assemblies()
        {
            string core = typeof(AssemblyFlowController).Assembly.GetName().Name;
            string net = typeof(AIChatClient).Assembly.GetName().Name;

            Assert.AreNotEqual(core, net,
                "规则层与旁路层必须是两个不同程序集，否则「AI 不参与判定」退回口头约定");
            Assert.AreEqual("BuildItVR.Core", core);
            Assert.AreEqual("BuildItVR.Net", net);
        }
    }
}
