using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>PRD FR-09: the four local error classes that cost score, plus the POST-only omissions.</summary>
    public enum BuildErrorKind
    {
        WrongOrder = 0,
        WrongBay = 1,
        WrongOrientation = 2,
        MissingOnPost = 3,
        MissingCable = 4
    }

    /// <summary>One recorded assembly mistake. Listed in the settlement sheet and counted by the score rule.</summary>
    public class BuildErrorEntry
    {
        public BuildErrorKind kind;
        public PartCategory category;
        public string message;
        public float atSecond;

        public BuildErrorEntry(BuildErrorKind kind, PartCategory category, string message, float atSecond)
        {
            this.kind = kind;
            this.category = category;
            this.message = message;
            this.atSecond = atSecond;
        }

        public string KindLabel
        {
            get
            {
                switch (kind)
                {
                    case BuildErrorKind.WrongOrder: return "顺序错";
                    case BuildErrorKind.WrongBay: return "插错槽";
                    case BuildErrorKind.WrongOrientation: return "方向反";
                    case BuildErrorKind.MissingCable: return "漏接线";
                    default: return "漏装";
                }
            }
        }
    }

    /// <summary>PRD §4.2 / §7.2: one guided assembly step with its own snap tolerance.</summary>
    public class BuildStepDef
    {
        public int index;
        public PartCategory category;
        public string title;
        public string action;
        public string why;
        public float positionTolerance;
        public float angleTolerance;
        public bool directional;
        public bool isPost;
        public int requiredSticks;

        public BuildStepDef(int index, PartCategory category, string title, string action, string why,
            float positionTolerance, float angleTolerance, bool directional, bool isPost, int requiredSticks)
        {
            this.index = index;
            this.category = category;
            this.title = title;
            this.action = action;
            this.why = why;
            this.positionTolerance = positionTolerance;
            this.angleTolerance = angleTolerance;
            this.directional = directional;
            this.isPost = isPost;
            this.requiredSticks = requiredSticks;
        }
    }

    /// <summary>
    /// PRD FR-07: the eight-step guided assembly state machine. It is deliberately local and rule-based —
    /// no network, no AI. It owns the step cursor, the stopwatch, mistakes, hints and the final score.
    /// </summary>
    public static class BuildFlow
    {
        public const int StepCount = 8;
        /// <summary>§4.4 uses "每超 30s −1"; the target build time is the 10-minute beginner target from §1.5.</summary>
        public const float TargetSeconds = 600f;
        public const string BestScoreKey = "starforge.build.best.score";
        public const string BestTimeKey = "starforge.build.best.time";

        public static readonly BuildStepDef[] Steps =
        {
            new BuildStepDef(0, PartCategory.Motherboard, "主板入箱",
                "把主板放进机箱，对准 9 个铜柱位后轻压固定",
                "主板是整机的骨架：CPU、内存、显卡、硬盘全都插在它上面，所以必须最先固定进机箱。",
                0.05f, 20f, false, false, 1),
            new BuildStepDef(1, PartCategory.CPU, "安装处理器 CPU",
                "抬起压杆 → 三角标记对齐 → 放入插槽 → 压下压杆",
                "CPU 插槽的三角标记是唯一防呆方向，装反会直接压弯针脚。",
                0.02f, 15f, true, false, 1),
            new BuildStepDef(2, PartCategory.Cooler, "安装散热器",
                "对准 CPU 上方的 4 个扣具孔位，对角交替压下并接上风扇线",
                "散热器把 CPU 的热量导到鳍片再由风扇带走；没有它，处理器几秒就会过热降频。",
                0.03f, 15f, false, false, 1),
            new BuildStepDef(3, PartCategory.RAM, "安装内存 ×2 (A2 / B2)",
                "掰开卡扣 → 缺口对齐 → 两端同时压到咔哒一声，两条装在 A2 / B2",
                "双通道要把两条内存插在同色的一组插槽（A2 / B2），缺口设计保证只能一个方向插入。",
                0.02f, 15f, true, false, 2),
            new BuildStepDef(4, PartCategory.Storage, "安装 M.2 固态硬盘",
                "斜插约 30° → 压平 → 扣上免工具卡扣",
                "M.2 的金手指缺口决定方向，先斜插再压平，金手指才能真正接触到底。",
                0.02f, 15f, true, false, 1),
            new BuildStepDef(5, PartCategory.GPU, "安装显卡",
                "对准 PCIe ×16 插槽 → 均匀压入 → 听到卡扣自动锁死",
                "显卡金手指缺口与 PCIe 插槽一一对应；锁扣不到位会导致接触不良、开机无显示。",
                0.03f, 12f, true, false, 1),
            new BuildStepDef(6, PartCategory.PSU, "安装电源 + 接线",
                "电源推入底部仓 → 接 24-pin 主板供电 → 接 8-pin CPU 供电",
                "24-pin 给主板整体供电，8-pin 专供 CPU；两根都插到位主机才有机会点亮。",
                0.05f, 20f, false, false, 1),
            new BuildStepDef(7, PartCategory.Motherboard, "开机自检 POST",
                "按下机箱正面的红色电源键，听 POST 蜂鸣",
                "POST 会逐项检查 CPU、内存、显卡与供电是否全部就位，全部通过才会进入系统。",
                0f, 0f, false, true, 1)
        };

        private static int current;
        private static float elapsed;
        private static bool running;
        private static bool complete;
        private static int hints;
        private static readonly List<BuildErrorEntry> log = new List<BuildErrorEntry>();
        private static readonly bool[] hintUsed = new bool[StepCount];

        public static int CurrentIndex { get { return current; } }
        public static float Elapsed { get { return elapsed; } }
        public static bool Running { get { return running; } }
        public static bool Complete { get { return complete; } }
        public static int HintCount { get { return hints; } }
        public static int ErrorCount { get { return log.Count; } }
        public static IList<BuildErrorEntry> ErrorLog { get { return log; } }

        public static BuildStepDef Current
        {
            get { return Steps[Mathf.Clamp(current, 0, StepCount - 1)]; }
        }

        public static void ResetAll()
        {
            current = 0;
            elapsed = 0f;
            running = false;
            complete = false;
            hints = 0;
            log.Clear();
            for (int i = 0; i < hintUsed.Length; i++) hintUsed[i] = false;
        }

        /// <summary>Called from the app's Update. Starts the clock on the first install and keeps the cursor honest.</summary>
        public static void Tick(float dt)
        {
            if (!running && !complete && GameState.InstalledCount > 0)
            {
                running = true;
                elapsed = 0f;
            }
            if (running && !complete && !GameState.Powered) elapsed += dt;
            if (!complete) AdvanceIfSatisfied();
        }

        private static bool StepSatisfied(BuildStepDef step)
        {
            if (step.isPost) return false;
            if (step.category == PartCategory.RAM) return GameState.RamSticks >= GameState.RamSticksRequired;
            if (step.category == PartCategory.PSU) return GameState.IsInstalled(PartCategory.PSU) && GameState.AllPowerCablesConnected;
            return GameState.IsInstalled(step.category);
        }

        private static void AdvanceIfSatisfied()
        {
            int guard = 0;
            while (current < StepCount && !Steps[current].isPost && StepSatisfied(Steps[current]) && guard++ < StepCount)
                current++;
            if (current >= StepCount) current = StepCount - 1;
        }

        /// <summary>PRD FR-09 ③: a part can only be seated while its step is the active one.</summary>
        public static bool CheckOrder(PartCategory category, out string reason)
        {
            if (complete)
            {
                reason = "整机已经装好并开机了，按 F2 可以重新开始一局装机";
                return false;
            }
            BuildStepDef step = Current;
            if (step.isPost)
            {
                reason = "硬件和供电都就位了  ·  接下来按机箱电源键做 POST 自检";
                return false;
            }
            if (step.category == category) { reason = null; return true; }
            reason = "顺序不对  ·  第 " + (step.index + 1) + " 步是「" + step.title + "」，先完成它再装" + Catalog.CategoryName(category);
            return false;
        }

        public static bool IsCurrentCategory(PartCategory category)
        {
            return !complete && !Current.isPost && Current.category == category;
        }

        /// <summary>Allocation-free order check used by per-frame highlight logic.</summary>
        public static bool IsOrderOpen(PartCategory category)
        {
            if (complete) return false;
            BuildStepDef step = Current;
            return !step.isPost && step.category == category;
        }

        public static bool IsDirectional(PartCategory category)
        {
            for (int i = 0; i < Steps.Length; i++)
                if (Steps[i].category == category) return Steps[i].directional;
            return false;
        }

        public static float AngleToleranceFor(PartCategory category)
        {
            for (int i = 0; i < Steps.Length; i++)
                if (Steps[i].category == category) return Steps[i].angleTolerance;
            return 15f;
        }

        /// <summary>Maps the PRD §7.2 centimetre tolerance onto the reticle's alignment cone.</summary>
        public static float PositionToleranceFor(PartCategory category)
        {
            for (int i = 0; i < Steps.Length; i++)
                if (Steps[i].category == category) return Steps[i].positionTolerance;
            return 0.03f;
        }

        public static void AfterInstall(PartCategory category)
        {
            if (!running && !complete)
            {
                running = true;
                elapsed = 0f;
            }
            AdvanceIfSatisfied();
        }

        public static void AfterCable()
        {
            AdvanceIfSatisfied();
        }

        public static void CompleteBuild()
        {
            AdvanceIfSatisfied();
            current = StepCount - 1;
            complete = true;
            running = false;
            SaveBest();
        }

        private static bool AlreadyLogged(BuildErrorKind kind, PartCategory category)
        {
            for (int i = 0; i < log.Count; i++)
                if (log[i].kind == kind && log[i].category == category) return true;
            return false;
        }

        /// <summary>PRD FR-19 / §4.4: records a mistake once per kind+part so repeated attempts never inflate the score. Returns null when it was already logged.</summary>
        public static BuildErrorEntry RecordError(BuildErrorKind kind, PartCategory category, string message)
        {
            if (AlreadyLogged(kind, category))
                return null;
            var entry = new BuildErrorEntry(kind, category, message, elapsed);
            log.Add(entry);
            return entry;
        }

        /// <summary>PRD FR-11: full check when the power key is pressed. Returns the problems found, already logged.</summary>
        public static List<BuildErrorEntry> ValidatePost()
        {
            var problems = new List<BuildErrorEntry>();
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                if (cat == PartCategory.RAM)
                {
                    if (GameState.RamSticks < GameState.RamSticksRequired)
                    {
                        int missing = GameState.RamSticksRequired - GameState.RamSticks;
                        AddProblem(problems, BuildErrorKind.MissingOnPost, cat,
                            "内存只插了 " + GameState.RamSticks + " 条，A2 / B2 双通道还缺 " + missing + " 条");
                    }
                }
                else if (!GameState.IsInstalled(cat))
                {
                    AddProblem(problems, BuildErrorKind.MissingOnPost, cat,
                        "还差「" + Catalog.CategoryName(cat) + "」没有装进机箱");
                }
            }
            if (!GameState.Atx24Connected)
                AddProblem(problems, BuildErrorKind.MissingCable, PartCategory.PSU, "24-pin 主板供电线没有接");
            if (!GameState.Eps8Connected)
                AddProblem(problems, BuildErrorKind.MissingCable, PartCategory.PSU, "8-pin CPU 供电线没有接");
            // Pressing power before the build is complete is ONE mistake (PRD FR-09 ④), no matter how many items
            // are missing: the full list is shown on the POST card, the score only takes a single 5-point hit.
            if (problems.Count > 0)
                RecordError(BuildErrorKind.MissingOnPost, problems[0].category,
                    "还没装齐就按了电源键  ·  POST 自检发现 " + problems.Count + " 项缺失");
            return problems;
        }

        private static void AddProblem(List<BuildErrorEntry> problems, BuildErrorKind kind, PartCategory cat, string message)
        {
            problems.Add(new BuildErrorEntry(kind, cat, message, elapsed));
        }

        /// <summary>PRD FR-18 / §4.3 ③: revealing a step's principle counts as one hint.</summary>
        public static bool RevealHint()
        {
            if (current < 0 || current >= StepCount) return false;
            if (hintUsed[current]) return false;
            hintUsed[current] = true;
            hints++;
            return true;
        }

        public static bool HintRevealed
        {
            get { return current >= 0 && current < StepCount && hintUsed[current]; }
        }

        /// <summary>PRD §4.4: 100 − 错误×5 − 提示×3 − 超时（每 30s −1），下限 0.</summary>
        public static int Score
        {
            get
            {
                int value = 100 - log.Count * 5 - hints * 3;
                float over = Mathf.Max(0f, elapsed - TargetSeconds);
                value -= Mathf.FloorToInt(over / 30f);
                return Mathf.Max(0, value);
            }
        }

        public static string Grade(int score)
        {
            if (score >= 95) return "S  教科书级装机";
            if (score >= 85) return "A  熟练装机师";
            if (score >= 70) return "B  合格装机";
            if (score >= 55) return "C  还需要练习";
            return "D  建议重来一遍";
        }

        /// <summary>Rule-based comment standing in for the AI summary until the backend lands.</summary>
        public static string Comment()
        {
            int errors = log.Count;
            string head;
            if (errors == 0) head = "零失误一次到位 —— 顺序、方向、供电全部正确，这就是教科书级的装机。";
            else if (errors <= 2) head = "整体很稳，只有 " + errors + " 次小失误；把防呆缺口和步骤顺序再确认一遍就能冲满分。";
            else if (errors <= 5) head = "流程走完了，但出现了 " + errors + " 次失误；建议先跟着 HUD 的步骤提示慢一点装。";
            else head = "失误偏多（" + errors + " 次），先把顺序和方向这两件事练熟，速度自然会起来。";
            return head + "  " + Suggestion();
        }

        private static string Suggestion()
        {
            for (int i = 0; i < log.Count; i++)
            {
                switch (log[i].kind)
                {
                    case BuildErrorKind.WrongOrder:
                        return "改进建议：按 主板 → CPU → 散热 → 内存 → 硬盘 → 显卡 → 电源 的顺序装，依赖关系本身就是最好的提示。";
                    case BuildErrorKind.WrongOrientation:
                        return "改进建议：注意 CPU 三角标记、内存与 M.2 的防呆缺口，装反是插不进去的。";
                    case BuildErrorKind.WrongBay:
                        return "改进建议：先看插槽丝印 —— CPU 在板上方、内存是长条槽、显卡走 PCIe ×16。";
                    case BuildErrorKind.MissingCable:
                    case BuildErrorKind.MissingOnPost:
                        return "改进建议：开机前数一遍 8 件硬件 + 24-pin + 8-pin 供电，缺一项 POST 都不会通过。";
                }
            }
            return "改进建议：保持这个手感，可以试试 5 分钟内完成整套装机。";
        }

        public static string[] BuildDetails()
        {
            if (log.Count == 0) return new string[] { "没有记录到任何错误  ·  完美的一次装机" };
            var lines = new List<string>();
            int max = Mathf.Min(log.Count, 6);
            for (int i = 0; i < max; i++)
            {
                var e = log[i];
                lines.Add((i + 1) + ". [" + e.KindLabel + "] " + e.message);
            }
            if (log.Count > max) lines.Add("… 还有 " + (log.Count - max) + " 条错误记录");
            return lines.ToArray();
        }

        public static bool HasBest { get { return PlayerPrefs.HasKey(BestScoreKey); } }
        public static int BestScore { get { return PlayerPrefs.GetInt(BestScoreKey, 0); } }
        public static float BestTime { get { return PlayerPrefs.GetFloat(BestTimeKey, 0f); } }

        private static void SaveBest()
        {
            int score = Score;
            bool better = !HasBest || score > BestScore || (score == BestScore && elapsed < BestTime);
            if (!better) return;
            PlayerPrefs.SetInt(BestScoreKey, score);
            PlayerPrefs.SetFloat(BestTimeKey, elapsed);
            PlayerPrefs.Save();
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
