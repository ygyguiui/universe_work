using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>The physical sub-actions a player performs around a single part insertion.</summary>
    public enum SubActionKind
    {
        LeverUp,
        LeverDown,
        LatchOpen,
        LatchClose,
        PressDown,
        Screw
    }

    /// <summary>One hands-on sub-action bound to a procedural anchor in the chassis (lever / latch / screw / press point).</summary>
    public class SubActionDef
    {
        public SubActionKind kind;
        public PartCategory category;
        public int cycle;
        public int index;
        /// <summary>Key shared with CaseController's procedural anchor (Interactable.actionKey).</summary>
        public string anchor;
        public string label;
        public string hint;
        public string doneText;

        public SubActionDef(SubActionKind kind, PartCategory category, int cycle, int index, string anchor,
            string label, string hint, string doneText)
        {
            this.kind = kind;
            this.category = category;
            this.cycle = cycle;
            this.index = index;
            this.anchor = anchor;
            this.label = label;
            this.hint = hint;
            this.doneText = doneText;
        }
    }

    /// <summary>One install pass of a category: what has to happen before the part goes in, and what locks it afterwards.</summary>
    public class SubActionCycle
    {
        public SubActionDef[] pre;
        public SubActionDef[] post;

        public SubActionCycle(SubActionDef[] pre, SubActionDef[] post)
        {
            this.pre = pre ?? new SubActionDef[0];
            this.post = post ?? new SubActionDef[0];
        }
    }

    /// <summary>
    /// PRD FR-07: hands-on sub-action state machine that sits underneath the existing 8-step BuildFlow.
    /// It never changes scoring: it only decides which mechanical step (lift the lever, open the latches, tighten the
    /// screws, press the module down) the player has to perform before the ordinary install completes.
    /// </summary>
    public static class AssemblyActions
    {
        private static readonly Dictionary<PartCategory, SubActionCycle[]> cycles = BuildCycles();
        private static readonly Dictionary<PartCategory, int> cycleIndex = new Dictionary<PartCategory, int>();
        private static readonly Dictionary<PartCategory, int> preDone = new Dictionary<PartCategory, int>();
        private static readonly Dictionary<PartCategory, int> postDone = new Dictionary<PartCategory, int>();
        private static readonly Dictionary<PartCategory, bool> seated = new Dictionary<PartCategory, bool>();

        static AssemblyActions()
        {
            ResetAll();
        }

        private static Dictionary<PartCategory, SubActionCycle[]> BuildCycles()
        {
            var map = new Dictionary<PartCategory, SubActionCycle[]>();

            // Step 1 — motherboard: four standoff screws, tightened in a diagonal cross.
            map[PartCategory.Motherboard] = new[]
            {
                new SubActionCycle(null, new[]
                {
                    new SubActionDef(SubActionKind.Screw, PartCategory.Motherboard, 0, 0, "mb.screw.0",
                        "拧紧主板固定螺丝 (1/4)", "对准主板左上角发光的螺丝，按住左键 / 手柄扳机 用螺丝刀拧紧", "主板螺丝 1/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Motherboard, 0, 1, "mb.screw.1",
                        "拧紧主板固定螺丝 (2/4)", "对角线交替：对准主板右下角的螺丝，按住左键 / 手柄扳机 拧紧", "主板螺丝 2/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Motherboard, 0, 2, "mb.screw.2",
                        "拧紧主板固定螺丝 (3/4)", "继续按住左键 / 手柄扳机拧紧主板右上角螺丝，让主板受力均匀", "主板螺丝 3/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Motherboard, 0, 3, "mb.screw.3",
                        "拧紧主板固定螺丝 (4/4)", "最后一颗：主板左下角螺丝，按住左键 / 手柄扳机 拧紧", "主板四颗螺丝全部拧紧 · 主板稳固入箱")
                })
            };

            // Step 2 — CPU: lift the load lever, drop the processor in, press the lever down.
            map[PartCategory.CPU] = new[]
            {
                new SubActionCycle(
                    new[]
                    {
                        new SubActionDef(SubActionKind.LeverUp, PartCategory.CPU, 0, 0, "cpu.lever",
                            "抬起 CPU 加载压杆", "准星对准 CPU 插槽旁的金属压杆，点击左键 / 按 E 把它扳起", "CPU 压杆已抬起 · 可以放入处理器")
                    },
                    new[]
                    {
                        new SubActionDef(SubActionKind.LeverDown, PartCategory.CPU, 0, 0, "cpu.lever",
                            "压下 CPU 加载压杆", "处理器已落位 —— 对准压杆点击左键 / 按 E 压下锁紧", "压杆已压下 · CPU 锁定到位")
                    })
            };

            // Step 3 — cooler: four corner screws, tightened diagonally (top-left → bottom-right → top-right → bottom-left).
            map[PartCategory.Cooler] = new[]
            {
                new SubActionCycle(null, new[]
                {
                    new SubActionDef(SubActionKind.Screw, PartCategory.Cooler, 0, 0, "cooler.screw.0",
                        "对角交替拧紧散热器螺丝 (1/4)", "对准散热器左上角发光的螺丝，按住左键 / 手柄扳机 拧紧", "散热器螺丝 1/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Cooler, 0, 1, "cooler.screw.1",
                        "对角交替拧紧散热器螺丝 (2/4)", "对角线交替更均匀：按住左键 / 手柄扳机拧紧散热器右下角螺丝", "散热器螺丝 2/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Cooler, 0, 2, "cooler.screw.2",
                        "对角交替拧紧散热器螺丝 (3/4)", "继续按住左键 / 手柄扳机拧紧散热器右上角螺丝，保持压力均衡", "散热器螺丝 3/4 已拧紧"),
                    new SubActionDef(SubActionKind.Screw, PartCategory.Cooler, 0, 3, "cooler.screw.3",
                        "对角交替拧紧散热器螺丝 (4/4)", "最后一颗：按住左键 / 手柄扳机拧紧散热器左下角螺丝，完成固定", "散热器四角已均匀锁紧")
                })
            };

            // Step 4 — memory ×2 (A2 / B2): open both latches, seat the stick, press it down until it clicks.
            var a2 = new SubActionCycle(
                new[]
                {
                    new SubActionDef(SubActionKind.LatchOpen, PartCategory.RAM, 0, 0, "ram.a2.latch0",
                        "掰开 A2 插槽上端卡扣", "A2 插槽两端各有一个卡扣：先对准上端发光的卡扣，点击左键 / 按 E 向外掰开", "A2 上端卡扣已打开"),
                    new SubActionDef(SubActionKind.LatchOpen, PartCategory.RAM, 0, 1, "ram.a2.latch1",
                        "掰开 A2 插槽下端卡扣", "再把 A2 插槽下端卡扣掰开，两端都打开后内存才能插入", "A2 两端卡扣均已打开")
                },
                new[]
                {
                    new SubActionDef(SubActionKind.PressDown, PartCategory.RAM, 0, 0, "ram.a2.press",
                        "向下压紧 A2 内存直到咔哒", "内存已对准缺口 —— 两端同时用力向下压，听到「咔哒」一声即到位", "A2 内存已压紧 · 两端卡扣自动扣合")
                });
            var b2 = new SubActionCycle(
                new[]
                {
                    new SubActionDef(SubActionKind.LatchOpen, PartCategory.RAM, 1, 0, "ram.b2.latch0",
                        "掰开 B2 插槽上端卡扣", "第二条内存装进同色 B2 插槽：先掰开 B2 上端发光卡扣", "B2 上端卡扣已打开"),
                    new SubActionDef(SubActionKind.LatchOpen, PartCategory.RAM, 1, 1, "ram.b2.latch1",
                        "掰开 B2 插槽下端卡扣", "再把 B2 插槽下端卡扣掰开，两端同时打开", "B2 两端卡扣均已打开")
                },
                new[]
                {
                    new SubActionDef(SubActionKind.PressDown, PartCategory.RAM, 1, 0, "ram.b2.press",
                        "向下压紧 B2 内存直到咔哒", "B2 内存已对准缺口 —— 两端同时向下压到「咔哒」一声", "B2 内存已压紧 · A2 / B2 双通道就位")
                });
            map[PartCategory.RAM] = new[] { a2, b2 };

            // Step 5 — M.2 SSD: twist open the tool-less latch, seat angled, press flat, clip the latch back.
            map[PartCategory.Storage] = new[]
            {
                new SubActionCycle(
                    new[]
                    {
                        new SubActionDef(SubActionKind.LatchOpen, PartCategory.Storage, 0, 0, "m2.latch",
                            "旋开 M.2 尾端免工具卡扣", "对准 M.2 插槽尾端发光的卡扣，点击左键 / 按 E 把它旋开", "M.2 卡扣已旋开 · 可以斜插硬盘")
                    },
                    new[]
                    {
                        new SubActionDef(SubActionKind.PressDown, PartCategory.Storage, 0, 0, "m2.press",
                            "把 M.2 固态硬盘压平", "斜插后的硬盘对准尾端向下压平，让金手指完全接触插槽", "M.2 已压平贴合螺丝柱"),
                        new SubActionDef(SubActionKind.LatchClose, PartCategory.Storage, 0, 1, "m2.latch",
                            "扣回 M.2 免工具卡扣", "最后对准尾端卡扣点击，把它旋回锁死固态硬盘", "M.2 卡扣已锁紧 · 固态硬盘固定到位")
                    })
            };

            // Step 6 — GPU: flip open the PCIe retention latch, press the card in, flip the latch back.
            map[PartCategory.GPU] = new[]
            {
                new SubActionCycle(
                    new[]
                    {
                        new SubActionDef(SubActionKind.LatchOpen, PartCategory.GPU, 0, 0, "gpu.latch",
                            "拨开 PCIe 插槽尾端卡扣", "对准显卡插槽前端的发光卡扣，点击左键 / 按 E 向外拨开", "PCIe 卡扣已拨开 · 可以压入显卡")
                    },
                    new[]
                    {
                        new SubActionDef(SubActionKind.LatchClose, PartCategory.GPU, 0, 0, "gpu.latch",
                            "按压显卡到位并锁死卡扣", "显卡已对准 PCIe ×16 插槽 —— 均匀压入后，对准卡扣点击将其拨回锁死", "PCIe 卡扣已锁死 · 显卡固定到位")
                    })
            };
            return map;
        }

        private static SubActionCycle[] Cycles(PartCategory cat)
        {
            SubActionCycle[] arr;
            return cycles.TryGetValue(cat, out arr) ? arr : null;
        }

        private static void EnsureKeys(PartCategory cat)
        {
            if (!cycleIndex.ContainsKey(cat)) cycleIndex[cat] = 0;
            if (!preDone.ContainsKey(cat)) preDone[cat] = 0;
            if (!postDone.ContainsKey(cat)) postDone[cat] = 0;
            if (!seated.ContainsKey(cat)) seated[cat] = false;
        }

        public static void ResetAll()
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                cycleIndex[cat] = 0;
                preDone[cat] = 0;
                postDone[cat] = 0;
                seated[cat] = false;
            }
        }

        public static void ResetCategory(PartCategory cat)
        {
            cycleIndex[cat] = 0;
            preDone[cat] = 0;
            postDone[cat] = 0;
            seated[cat] = false;
        }

        /// <summary>Current install pass of the category (RAM has two: A2, then B2).</summary>
        public static int CurrentCycle(PartCategory cat)
        {
            EnsureKeys(cat);
            return cycleIndex[cat];
        }

        public static bool IsComplete(PartCategory cat)
        {
            SubActionCycle[] arr = Cycles(cat);
            if (arr == null) return true;
            EnsureKeys(cat);
            return cycleIndex[cat] >= arr.Length;
        }

        private static SubActionCycle CurrentDef(PartCategory cat)
        {
            SubActionCycle[] arr = Cycles(cat);
            if (arr == null) return null;
            EnsureKeys(cat);
            int ci = cycleIndex[cat];
            return ci < 0 || ci >= arr.Length ? null : arr[ci];
        }

        public static SubActionDef[] PreActions(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            return c != null ? c.pre : new SubActionDef[0];
        }

        public static SubActionDef[] PostActions(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            return c != null ? c.post : new SubActionDef[0];
        }

        public static bool HasAnyPre(PartCategory cat)
        {
            return PreActions(cat).Length > 0;
        }

        public static bool HasPostActions(PartCategory cat)
        {
            return PostActions(cat).Length > 0;
        }

        /// <summary>All pre-seat preparations (lever up / latches open / latch twisted open) are done for the current cycle.</summary>
        public static bool PreSatisfied(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return true;
            EnsureKeys(cat);
            return preDone[cat] >= c.pre.Length;
        }

        public static bool IsSeatedPending(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return false;
            EnsureKeys(cat);
            return seated[cat];
        }

        public static bool AnySeatedPending()
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
                if (IsSeatedPending(Catalog.Categories[i])) return true;
            return false;
        }

        private static int FindAnchor(SubActionDef[] list, string anchor)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i].anchor == anchor) return i;
            return -1;
        }

        /// <summary>True once the named pre-action of the current cycle has been performed (RAM latches read this per end).</summary>
        public static bool IsPreDone(PartCategory cat, string anchor)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return false;
            int idx = FindAnchor(c.pre, anchor);
            if (idx < 0) return false;
            EnsureKeys(cat);
            return preDone[cat] > idx;
        }

        /// <summary>True once the named post-action is done; completed categories report true so visuals settle in the locked pose.</summary>
        public static bool IsPostDone(PartCategory cat, string anchor)
        {
            SubActionCycle[] arr = Cycles(cat);
            if (arr == null) return true;
            EnsureKeys(cat);
            if (cycleIndex[cat] >= arr.Length) return true;
            SubActionCycle c = arr[cycleIndex[cat]];
            int idx = FindAnchor(c.post, anchor);
            if (idx < 0) return false;
            return postDone[cat] > idx;
        }

        /// <summary>The next preparation action the player has to do before the part can drop in, or null.</summary>
        public static SubActionDef CurrentPre(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return null;
            EnsureKeys(cat);
            if (preDone[cat] >= c.pre.Length) return null;
            return c.pre[preDone[cat]];
        }

        /// <summary>The next fixing action for a seated part, or null.</summary>
        public static SubActionDef CurrentPost(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return null;
            EnsureKeys(cat);
            if (!seated[cat]) return null;
            if (postDone[cat] >= c.post.Length) return null;
            return c.post[postDone[cat]];
        }

        public static SubActionDef CurrentExpected(PartCategory cat)
        {
            return CurrentPost(cat) ?? CurrentPre(cat);
        }

        /// <summary>Marks the part as physically dropped into its socket/bay; fixing actions unlock.</summary>
        public static bool MarkSeated(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return false;
            EnsureKeys(cat);
            if (seated[cat] || preDone[cat] < c.pre.Length) return false;
            seated[cat] = true;
            postDone[cat] = 0;
            return true;
        }

        /// <summary>Called by CyberForgeApp.CompleteAssemblyInstall once GameState accepted the install; advances to the next cycle.</summary>
        public static void OnInstalled(PartCategory cat)
        {
            SubActionCycle[] arr = Cycles(cat);
            if (arr == null) return;
            EnsureKeys(cat);
            if (cycleIndex[cat] < arr.Length) cycleIndex[cat]++;
            preDone[cat] = 0;
            postDone[cat] = 0;
            seated[cat] = false;
        }

        /// <summary>
        /// Player clicked a procedural anchor. Accepts the click only when it matches the currently expected action of
        /// the category. Returns true when the action was performed; cycleFinished is true on the last fixing action.
        /// </summary>
        public static bool TryPerform(PartCategory cat, string anchor, out SubActionDef performed, out bool cycleFinished)
        {
            performed = null;
            cycleFinished = false;
            SubActionCycle c = CurrentDef(cat);
            if (c == null || string.IsNullOrEmpty(anchor)) return false;
            EnsureKeys(cat);
            if (!seated[cat])
            {
                SubActionDef pre = CurrentPre(cat);
                if (pre == null || pre.anchor != anchor) return false;
                preDone[cat] = preDone[cat] + 1;
                performed = pre;
                return true;
            }
            SubActionDef post = CurrentPost(cat);
            if (post == null || post.anchor != anchor) return false;
            postDone[cat] = Mathf.Min(c.post.Length, postDone[cat] + 1);
            performed = post;
            cycleFinished = postDone[cat] >= c.post.Length;
            return true;
        }

        /// <summary>Returns the already-performed definition for an anchor (used by the HUD prompt), or null when it is not expected now.</summary>
        public static SubActionDef Expected(PartCategory cat, string anchor)
        {
            SubActionDef cur = CurrentExpected(cat);
            return cur != null && cur.anchor == anchor ? cur : null;
        }

        /// <summary>HUD tag such as "子动作 2/4"; null when the current cycle is waiting for the part itself.</summary>
        public static string ProgressTag(PartCategory cat)
        {
            SubActionCycle c = CurrentDef(cat);
            if (c == null) return null;
            EnsureKeys(cat);
            int total = c.pre.Length + c.post.Length;
            if (total <= 0) return null;
            SubActionDef cur = CurrentExpected(cat);
            if (cur == null) return null;
            int done = preDone[cat] + (seated[cat] ? postDone[cat] : 0);
            return "子动作 " + Mathf.Clamp(done + 1, 1, total) + "/" + total;
        }

        /// <summary>Editor-QA only: jump a category to an explicit sub-action state for repeatable screenshots.</summary>
        public static void QaForce(PartCategory cat, int cycle, int pre, int post, bool isSeated)
        {
            EnsureKeys(cat);
            cycleIndex[cat] = Mathf.Max(0, cycle);
            preDone[cat] = Mathf.Max(0, pre);
            postDone[cat] = Mathf.Max(0, post);
            seated[cat] = isSeated;
        }
    }
}
