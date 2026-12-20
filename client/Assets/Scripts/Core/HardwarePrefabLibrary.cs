using UnityEngine;

namespace Starforge
{
    /// <summary>Resources-loaded manifest of editable hardware prefabs. 15 model prefabs + the tower CPU cooler used in the chassis.</summary>
    public class HardwarePrefabLibrary : ScriptableObject
    {
        [Tooltip("CPU tiers 0-2, GPU tiers 0-2, RAM tiers 0-2, Storage tiers 0-2, Motherboard tiers 0-2")]
        public GameObject[] models = new GameObject[15];
        public GameObject cpuTowerCooler;

        public GameObject GetModel(PartCategory category, int tier)
        {
            int index = (int)category * 3 + Mathf.Clamp(tier, 0, 2);
            if (models == null || index < 0 || index >= models.Length) return null;
            return models[index];
        }
    }
}
