using System.Collections.Generic;
using UnityEngine;

// Tint only spawned R-07 effects. Keep the original particle fade and shared materials.
internal static class R07ShotColor
{
    internal enum Effect { Bullet, Hit, Orb, Blast }
    internal static Color Of(PlayerGun gun) => gun switch
    {
        PlayerGun.Heavy => new Color(.74f, .16f, 1f),
        PlayerGun.Rapid => new Color(.02f, .96f, .94f),
        PlayerGun.Cryo => new Color(.085f, .34f, 1f),
        _ => new Color(.12f, 1f, .22f)
    };

    private static readonly List<ParticleSystem> layers = new(8);
    // Each effect uses a fixed hierarchy. Only the blast needs a different fade per gun.
    private static readonly Dictionary<(Effect effect, int layer, PlayerGun gun), Gradient> fades = new();

    internal static void Apply(GameObject instance, PlayerGun gun, Effect effect)
    {
        var tint = Of(gun);
        instance.GetComponentsInChildren(true, layers);
        for (int i = 0; i < layers.Count; i++)
        {
            var ps = layers[i];
            var main = ps.main;
            Color start = tint;
            start.a = main.startColor.colorMax.a;
            var overLife = ps.colorOverLifetime;
            bool blast = effect == Effect.Blast && overLife.enabled;
            main.startColor = blast ? new Color(1f, 1f, 1f, start.a) : start;
            if (!overLife.enabled) continue;
            var key = (effect, i, blast ? gun : PlayerGun.Standard);
            if (!fades.TryGetValue(key, out Gradient fade))
            {
                var old = overLife.color.gradientMax;
                if (old == null)
                {
                    main.startColor = start;
                    continue;
                }
                var keys = old.colorKeys;
                for (int j = 0; j < keys.Length; j++)
                {
                    Color original = keys[j].color;
                    float lightness = original.maxColorComponent;
                    float white = Mathf.Min(original.r, original.g, original.b);
                    keys[j].color = (blast ? Color.Lerp(tint, Color.white, .70f * white) : Color.white) * lightness;
                }
                // Keep the flash bright at ignition and expose the weapon hue as it expands.
                if (blast && ps.gameObject == instance && keys.Length > 2)
                {
                    keys[0].time = 0;
                    keys[1].time = .41f;
                    keys[1].color = Color.Lerp(tint, Color.white, .14f);
                }
                fade = new Gradient { mode = old.mode };
                fade.SetKeys(keys, old.alphaKeys);
                fades.Add(key, fade);
            }
            overLife.color = new ParticleSystem.MinMaxGradient(fade);
        }
        layers.Clear();
        if (effect == Effect.Orb && instance.GetComponentInChildren<Light>(true) is { } light)
            light.color = tint;
    }
}
