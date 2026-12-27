using System;
using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    public enum PartCategory
    {
        CPU = 0,
        GPU = 1,
        RAM = 2,
        Storage = 3,
        Motherboard = 4,
        Cooler = 5,
        PSU = 6
    }

    [Serializable]
    public class PartSpec
    {
        public PartCategory category;
        public string id;
        public string name;
        public string shortName;
        public string tierLabel;
        public string tagline;
        public string[] specLabels;
        public string[] specValues;
        public float score;
        public int price;

        public PartSpec(PartCategory category, string id, string name, string shortName, string tierLabel,
            string tagline, string[] specLabels, string[] specValues, float score, int price)
        {
            this.category = category;
            this.id = id;
            this.name = name;
            this.shortName = shortName;
            this.tierLabel = tierLabel;
            this.tagline = tagline;
            this.specLabels = specLabels;
            this.specValues = specValues;
            this.score = score;
            this.price = price;
        }

        public string PrimarySpec
        {
            get { return specValues != null && specValues.Length > 1 ? specValues[1] : ""; }
        }
    }

    public static class Catalog
    {
        public static readonly PartCategory[] Categories =
        {
            PartCategory.CPU, PartCategory.GPU, PartCategory.RAM, PartCategory.Storage, PartCategory.Motherboard,
            PartCategory.Cooler, PartCategory.PSU
        };

        public static readonly Dictionary<PartCategory, List<PartSpec>> Parts = new Dictionary<PartCategory, List<PartSpec>>
        {
            { PartCategory.CPU, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.CPU, "cpu_i5", "Intel Core i5-13600K", "i5-13600K", "入门 // ENTRY", "十四核混合架构 · 主流装机的可靠起点",
                        new[] { "核心 / 线程", "最高睿频", "智能缓存", "基础 / 最大功耗", "插槽" },
                        new[] { "14 核 / 20 线程", "5.1 GHz", "24 MB Intel Smart Cache", "125 W / 181 W", "LGA 1700" }, 620f, 1099),
                    new PartSpec(PartCategory.CPU, "cpu_i7", "Intel Core i7-14700K", "i7-14700K", "进阶 // SWEET SPOT", "二十核全能 · 游戏与创作双修",
                        new[] { "核心 / 线程", "最高睿频", "智能缓存", "基础 / 最大功耗", "插槽" },
                        new[] { "20 核 / 28 线程", "5.6 GHz", "33 MB Intel Smart Cache", "125 W / 253 W", "LGA 1700" }, 880f, 2699),
                    new PartSpec(PartCategory.CPU, "cpu_i9", "Intel Core i9-14900K", "i9-14900K", "旗舰 // FLAGSHIP", "二十四核睿频猛兽 · 把上限交给极限",
                        new[] { "核心 / 线程", "最高睿频", "智能缓存", "基础 / 最大功耗", "插槽" },
                        new[] { "24 核 / 32 线程", "6.0 GHz", "36 MB Intel Smart Cache", "125 W / 253 W", "LGA 1700" }, 1000f, 4299)
                }, p => p.category == PartCategory.CPU) },
            { PartCategory.GPU, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.GPU, "gpu_2060", "NVIDIA GeForce RTX 2060 6GB", "RTX 2060", "入门 // ENTRY", "1080P 光追入门 · 双风扇经典甜品",
                        new[] { "显存", "架构", "CUDA 核心", "加速频率", "功耗" },
                        new[] { "6 GB GDDR6", "Turing", "1920", "1.68 GHz", "160 W" }, 480f, 1599),
                    new PartSpec(PartCategory.GPU, "gpu_3080", "NVIDIA GeForce RTX 3080 10GB", "RTX 3080", "进阶 // SWEET SPOT", "4K 光追高性能 · 大带宽次旗舰",
                        new[] { "显存", "架构", "CUDA 核心", "加速频率", "功耗" },
                        new[] { "10 GB GDDR6X", "Ampere", "8704", "1.71 GHz", "320 W" }, 880f, 4499),
                    new PartSpec(PartCategory.GPU, "gpu_4090", "NVIDIA GeForce RTX 4090 24GB", "RTX 4090", "旗舰 // FLAGSHIP", "4K 性能猛兽 · 为极致画面而生",
                        new[] { "显存", "架构", "CUDA 核心", "加速频率", "功耗" },
                        new[] { "24 GB GDDR6X", "Ada Lovelace", "16384", "2.52 GHz", "450 W" }, 1000f, 14999)
                }, p => p.category == PartCategory.GPU) },
            { PartCategory.RAM, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.RAM, "ram_16", "Corsair Vengeance RGB PRO 16GB DDR4 3200", "16GB DDR4", "入门 // ENTRY", "稳定双通道 · 日常与网游足够",
                        new[] { "容量", "频率", "时序", "类型", "灯光" },
                        new[] { "16 GB (2×8GB)", "3200 MT/s", "CL16", "DDR4 双通道", "幻彩 RGB 导光条" }, 520f, 259),
                    new PartSpec(PartCategory.RAM, "ram_32", "KLEVV FIT V 32GB DDR5 6000", "32GB DDR5", "进阶 // SWEET SPOT", "游戏创作的黄金容量 · 高频低延迟",
                        new[] { "容量", "频率", "时序", "类型", "灯光" },
                        new[] { "32 GB (2×16GB)", "6000 MT/s", "CL30", "DDR5 双通道", "白色无光马甲" }, 800f, 699),
                    new PartSpec(PartCategory.RAM, "ram_64", "T-Force DELTA RGB 64GB DDR5 6400", "64GB DDR5", "旗舰 // FLAGSHIP", "重度创作旗舰 · 让灵感不被内存打断",
                        new[] { "容量", "频率", "时序", "类型", "灯光" },
                        new[] { "64 GB (2×32GB)", "6400 MT/s", "CL34", "DDR5 双通道", "幻彩 RGB 导光条" }, 950f, 1599)
                }, p => p.category == PartCategory.RAM) },
            { PartCategory.Storage, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.Storage, "ssd_sata", "NOVA SATA SSD 1TB", "1TB SATA", "入门 // ENTRY", "告别机械盘 · 预算友好的容量升级",
                        new[] { "容量", "接口", "顺序读取", "顺序写入", "形态" },
                        new[] { "1 TB", "SATA III 6Gb/s", "最高 550 MB/s", "最高 500 MB/s", "2.5 英寸" }, 480f, 399),
                    new PartSpec(PartCategory.Storage, "ssd_nvme", "PULSE NVMe SSD 2TB", "2TB NVMe", "进阶 // SWEET SPOT", "PCIe 4.0 高速盘 · 游戏创作秒载",
                        new[] { "容量", "接口", "顺序读取", "顺序写入", "形态" },
                        new[] { "2 TB", "PCIe 4.0 ×4 / NVMe", "最高 7400 MB/s", "最高 6600 MB/s", "M.2 2280" }, 820f, 899),
                    new PartSpec(PartCategory.Storage, "ssd_gen5", "APEX Gen5 SSD 4TB", "4TB Gen5", "旗舰 // FLAGSHIP", "次世代 PCIe 5.0 · 海量空间疾速读写",
                        new[] { "容量", "接口", "顺序读取", "顺序写入", "形态" },
                        new[] { "4 TB", "PCIe 5.0 ×4 / NVMe", "最高 12400 MB/s", "最高 11800 MB/s", "M.2 2280" }, 1000f, 2499)
                }, p => p.category == PartCategory.Storage) },
            { PartCategory.Motherboard, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.Motherboard, "mb_b760", "NEXUS B760M // D4", "B760M", "入门 // ENTRY", "紧凑实用 · 为 Intel 主流平台打好底座",
                        new[] { "芯片组", "CPU 插槽", "内存", "扩展插槽", "供电" },
                        new[] { "Intel B760", "LGA 1700", "4×DDR4 · 最高 128GB", "PCIe 4.0 ×16 · 双 M.2", "8+1 相数字供电" }, 520f, 699),
                    new PartSpec(PartCategory.Motherboard, "mb_z790", "AURORA Z790 // D5", "Z790", "进阶 // SWEET SPOT", "均衡黑科技 · D5 高频与超频无忧",
                        new[] { "芯片组", "CPU 插槽", "内存", "扩展插槽", "供电" },
                        new[] { "Intel Z790", "LGA 1700", "4×DDR5 · 最高 192GB", "PCIe 5.0 ×16 · 四 M.2", "16+1 相智能供电" }, 820f, 1699),
                    new PartSpec(PartCategory.Motherboard, "mb_omega", "OMEGA Z790 PRO", "Z790 PRO", "旗舰 // FLAGSHIP", "堆料旗舰 · 为每一瓦极限性能而生",
                        new[] { "芯片组", "CPU 插槽", "内存", "扩展插槽", "供电" },
                        new[] { "Intel Z790", "LGA 1700", "4×DDR5 · 最高 192GB", "PCIe 5.0 ×16 · 五 M.2", "20+1+2 相旗舰供电" }, 960f, 3899)
                }, p => p.category == PartCategory.Motherboard) },
            { PartCategory.Cooler, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.Cooler, "cool_a120", "FROST EDGE A120", "A120 风冷", "入门 // ENTRY", "单塔单扇风冷 · 安静又省钱的第一选择",
                        new[] { "类型", "风扇", "热管", "塔高", "噪音" },
                        new[] { "单塔风冷", "120 mm ×1", "4× Ø6 mm 镀镍", "155 mm", "≤ 28 dBA" }, 500f, 199),
                    new PartSpec(PartCategory.Cooler, "cool_aio240", "GLACIER 240 AIO", "240 水冷", "进阶 // SWEET SPOT", "240 一体式水冷 · 压得住高功耗旗舰",
                        new[] { "类型", "风扇", "冷排", "水泵转速", "噪音" },
                        new[] { "240 mm 一体式水冷", "120 mm ×2", "277 × 120 × 27 mm", "3100 RPM", "≤ 32 dBA" }, 780f, 799),
                    new PartSpec(PartCategory.Cooler, "cool_aio360", "ABYSS 360 ARGB", "360 水冷", "旗舰 // FLAGSHIP", "360 三风扇冷排 · 极限超频也从容",
                        new[] { "类型", "风扇", "冷排", "水泵转速", "噪音" },
                        new[] { "360 mm 一体式水冷", "120 mm ×3", "397 × 120 × 30 mm", "3200 RPM", "≤ 30 dBA" }, 940f, 1499)
                }, p => p.category == PartCategory.Cooler) },
            { PartCategory.PSU, Filter(new List<PartSpec>
                {
                    new PartSpec(PartCategory.PSU, "psu_550", "SURGE 550W BRONZE", "550W 铜牌", "入门 // ENTRY", "80+ 铜牌直出 · 主流平台稳定够用",
                        new[] { "额定功率", "认证", "模组", "风扇", "供电接口" },
                        new[] { "550 W", "80 PLUS 铜牌", "非模组", "120 mm", "24-pin / 8-pin EPS / 双 8-pin PCIe" }, 500f, 329),
                    new PartSpec(PartCategory.PSU, "psu_750", "Corsair CX750 ATX 3.1 White", "750W 金牌", "进阶 // SWEET SPOT", "纯白短机身 · 金牌直出 ATX 3.1",
                        new[] { "额定功率", "认证", "模组", "风扇", "供电接口" },
                        new[] { "750 W", "Cybenetics 金牌", "非模组", "120 mm", "24-pin / 双 8-pin EPS / 12V-2x6 / 三 8-pin PCIe" }, 780f, 699),
                    new PartSpec(PartCategory.PSU, "psu_1000", "Corsair RM1000e 1000W GOLD", "1000W 金牌", "旗舰 // FLAGSHIP", "80+ 金牌全模 · 原生 12VHPWR 为旗舰预留余量",
                        new[] { "额定功率", "认证", "模组", "风扇", "供电接口" },
                        new[] { "1000 W", "80 PLUS 金牌", "全模组", "120 mm", "24-pin / 双 8-pin EPS / 12VHPWR / 四 8-pin PCIe" }, 940f, 1399)
                }, p => p.category == PartCategory.PSU) }
        };

        private static List<PartSpec> Filter(List<PartSpec> parts, Func<PartSpec, bool> predicate)
        {
            return parts;
        }

        public static string CategoryName(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "处理器";
                case PartCategory.GPU: return "显卡";
                case PartCategory.RAM: return "内存条";
                case PartCategory.Storage: return "硬盘";
                case PartCategory.Motherboard: return "主板";
                case PartCategory.Cooler: return "散热器";
                default: return "电源";
            }
        }

        public static string CategoryShort(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "CPU";
                case PartCategory.GPU: return "显卡";
                case PartCategory.RAM: return "内存";
                case PartCategory.Storage: return "硬盘";
                case PartCategory.Motherboard: return "主板";
                case PartCategory.Cooler: return "散热";
                default: return "电源";
            }
        }

        public static string CategoryEnglish(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "PROCESSOR";
                case PartCategory.GPU: return "GRAPHICS";
                case PartCategory.RAM: return "MEMORY";
                case PartCategory.Storage: return "STORAGE";
                case PartCategory.Motherboard: return "MOTHERBOARD";
                case PartCategory.Cooler: return "COOLING";
                default: return "POWER SUPPLY";
            }
        }

        public static string CategoryGlyph(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "CPU";
                case PartCategory.GPU: return "GPU";
                case PartCategory.RAM: return "RAM";
                case PartCategory.Storage: return "SSD";
                case PartCategory.Motherboard: return "MB";
                case PartCategory.Cooler: return "COOL";
                default: return "PSU";
            }
        }

        public static string CategoryTagline(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return "计算之心 · 决定整机的响应速度与生产力上限";
                case PartCategory.GPU: return "图形引擎 · 光追、高帧率与 AI 加速的底气";
                case PartCategory.RAM: return "数据高速路 · 让更多程序与灵感同时在线";
                case PartCategory.Storage: return "时空压缩器 · 缩短每一次加载与创作的等待";
                case PartCategory.Motherboard: return "整机骨架 · 连接并释放每一颗核心的潜能";
                case PartCategory.Cooler: return "温度掌控 · 让每一瓦性能稳定地释放出来";
                default: return "能量心脏 · 为整机输送稳定而纯净的电力";
            }
        }

        public static Color CategoryColor(PartCategory category)
        {
            switch (category)
            {
                case PartCategory.CPU: return UITheme.Hex("#29E8FF");
                case PartCategory.GPU: return UITheme.Hex("#FF3E9E");
                case PartCategory.RAM: return UITheme.Hex("#A8FF56");
                case PartCategory.Storage: return UITheme.Hex("#FFB340");
                case PartCategory.Motherboard: return UITheme.Hex("#A982FF");
                case PartCategory.Cooler: return UITheme.Hex("#38F0C8");
                default: return UITheme.Hex("#FF7A45");
            }
        }

        public static string HexRGB(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }
    }

    /// <summary>Owns the mutable build. Catalog data itself stays immutable.</summary>
    public static class GameState
    {
        private static readonly Dictionary<PartCategory, int> selected = new Dictionary<PartCategory, int>();
        private static readonly HashSet<PartCategory> installed = new HashSet<PartCategory>();
        public static bool Powered { get; private set; }
        public static bool Atx24Connected { get; private set; }
        public static bool Eps8Connected { get; private set; }
        public static bool AllPowerCablesConnected { get { return Atx24Connected && Eps8Connected; } }

        /// <summary>How many DIMMs a complete build needs (PRD §4.2 step 4, A2 + B2).</summary>
        public const int RamSticksRequired = 2;
        /// <summary>Total physical installs: every category once, plus the second memory stick.</summary>
        public static int RequiredItems { get { return Catalog.Categories.Length + (RamSticksRequired - 1); } }
        public static bool AllHardwareInstalled { get { return InstalledCount >= RequiredItems; } }
        public static event Action Changed;

        static GameState()
        {
            Reset();
        }

        /// <summary>Memory is a counted part: 0, 1 or 2 sticks live in the A2/B2 slots.</summary>
        public static int RamSticks { get; private set; }

        public static int SelectedCount { get { return selected.Count; } }

        public static int InstalledCount
        {
            get
            {
                int count = RamSticks;
                for (int i = 0; i < Catalog.Categories.Length; i++)
                {
                    PartCategory category = Catalog.Categories[i];
                    if (category != PartCategory.RAM && installed.Contains(category)) count++;
                }
                return count;
            }
        }

        public static void Reset()
        {
            selected.Clear();
            installed.Clear();
            RamSticks = 0;
            Powered = false;
            Atx24Connected = false;
            Eps8Connected = false;
            // The editor may keep statics alive between play sessions, so the 8-step cursor must follow a state reset.
            BuildFlow.ResetAll();
            AssemblyActions.ResetAll();
            Raise();
        }

        public static bool HasSelection(PartCategory category)
        {
            return selected.ContainsKey(category);
        }

        public static PartSpec GetSelected(PartCategory category)
        {
            int index;
            if (!selected.TryGetValue(category, out index)) return null;
            return Catalog.Parts[category][index];
        }

        public static int GetSelectedIndex(PartCategory category)
        {
            int index;
            return selected.TryGetValue(category, out index) ? index : -1;
        }

        public static bool Select(PartCategory category, int index)
        {
            if (index < 0 || index >= Catalog.Parts[category].Count) return false;
            int previous;
            if (selected.TryGetValue(category, out previous) && previous == index) return false;
            selected[category] = index;
            // Changing a chosen part requires reinstalling it.
            installed.Remove(category);
            if (category == PartCategory.RAM) RamSticks = 0;
            Powered = false;
            // Replacing hardware breaks the power harness; reconnect after re-assembly.
            Atx24Connected = false;
            Eps8Connected = false;
            Raise();
            return true;
        }

        /// <summary>Realistic insertion prerequisite: the motherboard is the backbone and must be mounted first.</summary>
        public static bool CanInstallPart(PartCategory category, out string reason)
        {
            if (!selected.ContainsKey(category))
            {
                reason = "尚未选购" + Catalog.CategoryName(category) + "，请先去霓虹集市";
                return false;
            }
            if (category == PartCategory.RAM)
            {
                if (RamSticks >= RamSticksRequired)
                {
                    reason = "内存已经插满两条，A2 / B2 双通道就位了";
                    return false;
                }
            }
            else if (installed.Contains(category))
            {
                reason = Catalog.CategoryName(category) + "已经安装好了";
                return false;
            }
            if (category == PartCategory.Cooler && !installed.Contains(PartCategory.CPU))
            {
                reason = "散热器必须压在 CPU 上，先把处理器装进主板插槽";
                return false;
            }
            if (category != PartCategory.Motherboard && !installed.Contains(PartCategory.Motherboard))
            {
                reason = "主板是整机的骨架，必须先把主板固定到机箱里";
                return false;
            }
            reason = null;
            return true;
        }

        public static bool Install(PartCategory category)
        {
            string reason;
            if (!CanInstallPart(category, out reason)) return false;
            if (category == PartCategory.RAM) RamSticks++;
            else installed.Add(category);
            Raise();
            return true;
        }

        public static bool ConnectPowerCable(bool atx24)
        {
            if (!AllHardwareInstalled) return false;
            if (atx24)
            {
                if (Atx24Connected) return false;
                Atx24Connected = true;
            }
            else
            {
                if (Eps8Connected) return false;
                Eps8Connected = true;
            }
            Raise();
            return true;
        }

        public static bool IsInstalled(PartCategory category)
        {
            if (category == PartCategory.RAM) return RamSticks >= RamSticksRequired;
            return installed.Contains(category);
        }

        public static void SetPowered(bool value)
        {
            if (Powered == value) return;
            Powered = value;
            Raise();
        }

        public static float TotalScore()
        {
            float total = 0f;
            foreach (var category in Catalog.Categories)
            {
                var spec = GetSelected(category);
                if (spec != null) total += spec.score;
            }
            return total;
        }

        public static long TotalPrice()
        {
            long total = 0;
            foreach (var category in Catalog.Categories)
            {
                var spec = GetSelected(category);
                if (spec != null) total += spec.price;
            }
            return total;
        }

        public static string Rating()
        {
            float score = TotalScore();
            if (score >= 6300f) return "S+  星际旗舰";
            if (score >= 5400f) return "S   性能猛兽";
            if (score >= 4500f) return "A   全能主力";
            if (score >= 3800f) return "B   轻快主流";
            return "C   入门起航";
        }

        private static void Raise()
        {
            var handler = Changed;
            if (handler != null) handler();
        }
    }
}
