using System.Collections.Generic;

namespace Starforge
{
    /// <summary>
    /// Translates STARFORGE runtime concepts onto the frozen backend contract (PRD §13.1).
    ///
    /// The backend knowledge base (server/app/knowledge/steps.json) numbers the eight steps in the old PRD order
    /// (主板+CPU → 内存 → M.2 → 散热器 → 主板入箱 → 电源 → 显卡 → POST), while <see cref="BuildFlow"/> runs the
    /// STARFORGE order (主板入箱 → CPU → 散热器 → 内存 → M.2 → 显卡 → 电源 → POST). Rather than renumber either side,
    /// every request goes through this single mapping table. It is the only place that knows about the difference.
    /// </summary>
    public static class ApiStepMap
    {
        /// <summary>Flow step (0-based BuildFlow index) → backend stepIndex (1..8).</summary>
        private static readonly int[] FlowToBackend = { 5, 1, 4, 2, 3, 7, 6, 8 };

        public const int BackendPostStep = 8;
        public const int BackendPsuStep = 6;

        /// <summary>Backend stepIndex (1..8) for the given 0-based BuildFlow index.</summary>
        public static int ToBackendStep(int flowIndex)
        {
            int clamped = flowIndex < 0 ? 0 : (flowIndex > BuildFlow.StepCount - 1 ? BuildFlow.StepCount - 1 : flowIndex);
            return FlowToBackend[clamped];
        }

        /// <summary>Backend stepIndex for the step the player is currently on.</summary>
        public static int CurrentBackendStep { get { return ToBackendStep(BuildFlow.CurrentIndex); } }

        /// <summary>Backend knowledge-base partId for a hardware category ("mb", "cpu", "ram", ...).</summary>
        public static string PartId(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.Motherboard: return "mb";
                case PartCategory.CPU: return "cpu";
                case PartCategory.Cooler: return "cooler";
                case PartCategory.RAM: return "ram";
                case PartCategory.Storage: return "ssd";
                case PartCategory.GPU: return "gpu";
                case PartCategory.PSU: return "psu";
                default: return "mb";
            }
        }

        /// <summary>Chinese part name as it appears in the backend knowledge tags (CPU / 内存 / 固态硬盘 ...).</summary>
        public static string PartLabel(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "CPU";
                case PartCategory.GPU: return "显卡";
                case PartCategory.RAM: return "内存";
                case PartCategory.Storage: return "固态硬盘";
                case PartCategory.Motherboard: return "主板";
                case PartCategory.Cooler: return "散热器";
                default: return "电源";
            }
        }

        /// <summary>Categories that are installed in the case right now, in backend partId vocabulary.</summary>
        public static string[] InstalledPartIds()
        {
            var list = new List<string>();
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                if (GameState.IsInstalled(cat)) list.Add(PartId(cat));
            }
            return list.ToArray();
        }

        /// <summary>STARFORGE mistake class → backend knowledge-base errorType token.</summary>
        public static string ErrorType(BuildErrorKind kind)
        {
            switch (kind)
            {
                case BuildErrorKind.WrongOrder: return "wrong_order";
                case BuildErrorKind.WrongBay: return "wrong_slot";
                case BuildErrorKind.WrongOrientation: return "orientation";
                case BuildErrorKind.MissingCable: return "missing_part";
                default: return "missing_part";
            }
        }

        /// <summary>Part the backend should talk about: the part in hand, or the cable / POST check for power errors.</summary>
        public static string PartIdForError(BuildErrorKind kind, PartCategory category, string message)
        {
            if (kind == BuildErrorKind.MissingOnPost) return "post_check";
            if (kind == BuildErrorKind.MissingCable)
            {
                string text = message ?? string.Empty;
                if (text.Contains("24-pin") || text.Contains("24pin") || text.Contains("24 pin")) return "cable_24p";
                return "cable_8p";
            }
            return PartId(category);
        }

        /// <summary>Backend stepIndex the mistake belongs to. POST omissions always land on step 8; power cabling on step 6.</summary>
        public static int BackendStepForError(BuildErrorKind kind, PartCategory category)
        {
            if (kind == BuildErrorKind.MissingOnPost) return BackendPostStep;
            if (kind == BuildErrorKind.MissingCable) return BackendPsuStep;
            for (int i = 0; i < BuildFlow.Steps.Length; i++)
                if (!BuildFlow.Steps[i].isPost && BuildFlow.Steps[i].category == category)
                    return FlowToBackend[i];
            return CurrentBackendStep;
        }

        /// <summary>Local explanation used whenever the backend cannot be reached (PRD FR-38 degrade to local copy).</summary>
        public static string LocalErrorCause(BuildErrorKind kind, PartCategory category)
        {
            string part = Catalog.CategoryName(category);
            switch (kind)
            {
                case BuildErrorKind.WrongOrder:
                    return "当前步骤还没完成，装 " + part + " 之前得先把上一步做完。按左侧步骤卡的顺序来：主板 → CPU → 散热 → 内存 → 硬盘 → 显卡 → 电源。";
                case BuildErrorKind.WrongBay:
                    return part + " 只能装进它自己的插槽；刚才那个靶心对应的是另一种配件。看准 " + part + " 的发光靶心再放入。";
                case BuildErrorKind.WrongOrientation:
                    return part + " 有防呆缺口 / 三角标记，方向不对插不进去。按 R 旋转，让标记对齐插槽后再放入。";
                case BuildErrorKind.MissingCable:
                    return "电源装好了，但供电线还没接齐。24-pin 给主板整体供电，8-pin 专供 CPU，两根都到位才能开机。";
                default:
                    return "POST 自检发现还有配件没装齐。按提示把缺的硬件和供电线补齐，再按一次电源键。";
            }
        }
    }
}
