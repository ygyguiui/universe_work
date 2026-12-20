using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>Drives emissive LEDs and fans on a hardware model. Serialized into the static scene for baked parts.</summary>
    public class HardwareDynamic : MonoBehaviour
    {
        [SerializeField] private List<Material> emissiveMaterials = new List<Material>();
        [SerializeField] private List<Color> emissiveColors = new List<Color>();
        [SerializeField] private List<float> emissivePowers = new List<float>();
        [SerializeField] private List<Transform> rotors = new List<Transform>();
        [SerializeField] private List<float> rotorSpeeds = new List<float>();
        public float targetPower = 1f;
        public float power = 1f;
        public float spinLevel = 1f;
        public float powerRiseSpeed = 0.7f;
        public float spinRiseSpeed = 1.25f;
        public bool pulseEmissive = false;
        public bool allowSpin = true;
        private float lastAppliedPower = -1f;

        public Material AddEmissive(string name, Color color, float basePower)
        {
            float effectivePower = basePower * 0.55f;
            var mat = Kit.NewSolid(name, new Color(0.07f, 0.09f, 0.12f), 0.3f, 0.6f, color, effectivePower);
            emissiveMaterials.Add(mat);
            emissiveColors.Add(color);
            emissivePowers.Add(effectivePower);
            return mat;
        }

        public void RegisterRotor(Transform rotor, float degreesPerSecond)
        {
            rotors.Add(rotor);
            rotorSpeeds.Add(degreesPerSecond);
        }

        public void SetTarget(float value) { targetPower = Mathf.Clamp01(value); }

        public void SetImmediate(float value)
        {
            targetPower = power = Mathf.Clamp01(value);
            spinLevel = allowSpin ? power : 0f;
            ApplyEmission(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            power = Mathf.MoveTowards(power, targetPower, dt * powerRiseSpeed);
            spinLevel = allowSpin ? Mathf.MoveTowards(spinLevel, targetPower, dt * spinRiseSpeed) : 0f;
            ApplyEmission(false);
            if (dt > 0f)
            {
                for (int i = 0; i < rotors.Count; i++)
                {
                    if (rotors[i] != null) rotors[i].Rotate(Vector3.forward, rotorSpeeds[i] * spinLevel * dt, Space.Self);
                }
            }
        }

        private void ApplyEmission(bool force)
        {
            if (!force && Mathf.Abs(power - lastAppliedPower) < 0.0005f) return;
            lastAppliedPower = power;
            float pulse = pulseEmissive ? 0.90f + 0.10f * Mathf.Sin(Time.time * 2.4f + transform.position.x) : 1f;
            for (int i = 0; i < emissiveMaterials.Count; i++)
            {
                if (emissiveMaterials[i] != null)
                    Kit.SetEmission(emissiveMaterials[i], emissiveColors[i], emissivePowers[i] * power * pulse);
            }
        }
    }
}
