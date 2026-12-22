using System.Collections.Generic;
using UnityEngine;

internal sealed class OrbitBreakLaserEffects
{
    private const int ArenaWidth = 1000;
    private const int ArenaHeight = 560;
    private const int TextureWidth = 1000;
    private const int TextureHeight = 560;
    private const float HalfBeamWidth = 32;
    private const float GlowWidth = 56;
    private const float BeamDuration = .21f;
    private static readonly Color Crimson = new Color(1f, .08f, .12f);
    private static readonly Color Scarlet = new Color(1f, .32f, .27f);
    private static readonly Color Ember = new Color(1f, .16f, .06f);

    private struct BeamArt
    {
        public Texture2D Active;
        public Texture2D Warning;
    }

    private struct Fragment
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Born;
        public float Lifetime;
        public float Size;
        public float Rotation;
        public float Spin;
        public Color Color;
    }

    private readonly Dictionary<int, BeamArt> art = new Dictionary<int, BeamArt>();
    private readonly List<Fragment> fragments = new List<Fragment>();
    private System.Random random = new System.Random(1404);

    public void Reset()
    {
        fragments.Clear();
        random = new System.Random(1404);
    }

    public void Dispose()
    {
        foreach (BeamArt beam in art.Values)
        {
            Object.Destroy(beam.Active);
            Object.Destroy(beam.Warning);
        }
        art.Clear();
        fragments.Clear();
    }

    private static int AngleKey(float angle)
    {
        return Mathf.RoundToInt(Mathf.Repeat(angle, 180));
    }

    public void Prepare(float angle)
    {
        int key = AngleKey(angle);
        if (art.ContainsKey(key))
            return;

        BuildPixels(key, out Color32[] active, out Color32[] warning);
        art.Add(key, new BeamArt
        {
            Active = MakeTexture("Energy laser " + key, active),
            Warning = MakeTexture("Laser warning " + key, warning)
        });
    }

    public void DrawBeam(Vector2 center, float angle, float fireTime, float time)
    {
        Prepare(angle);
        BeamArt beam = art[AngleKey(angle)];
        bool active = time >= fireTime;
        float opacity = active
            ? Mathf.Lerp(1, .82f, Mathf.Clamp01((time - fireTime) / BeamDuration))
            : Mathf.Lerp(.6f, 1, Mathf.Clamp01(1 - (fireTime - time) * 2));

        Color previous = GUI.color;
        GUI.color = new Color(1, 1, 1, opacity);
        // The diagonal is baked into a large, axis-aligned texture. The arena
        // clips its edges independently of the editor window's aspect ratio.
        GUI.DrawTexture(new Rect(center.x - ArenaWidth, center.y - ArenaHeight,
            ArenaWidth * 2, ArenaHeight * 2), active ? beam.Active : beam.Warning);
        GUI.color = previous;
    }

    public void EmitFragments(Vector2 center, float angle, float time)
    {
        float radians = angle * Mathf.Deg2Rad;
        Vector2 axis = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        Vector2 normal = new Vector2(-axis.y, axis.x);
        Vector2 span = ClipSpan(center, axis);
        int count = Mathf.Clamp(Mathf.CeilToInt((span.y - span.x) / 65), 6, 18);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < count; i++)
            {
                float progress = Mathf.Clamp01((i + .5f + Range(-.3f, .3f)) / count);
                float along = Mathf.Lerp(span.x, span.y, progress);
                Vector2 point = center + axis * along + normal * side * Range(27, 35);
                AddFragment(point, normal * side * Range(115, 265) + axis * Range(-70, 70), time,
                    i % 4 == 0 ? Ember : i % 2 == 0 ? Scarlet : Crimson);
            }
        }
    }

    public void EmitRailFragments(Vector2 center, Vector2 direction, float radius, float time, bool launch)
    {
        // Skip particles when the rail is well beyond the visible arena.
        float margin = radius + 18;
        if (center.x < -margin || center.x > ArenaWidth + margin ||
            center.y < -margin || center.y > ArenaHeight + margin)
            return;

        Vector2 axis = direction.normalized;
        Vector2 normal = new Vector2(-axis.y, axis.x);
        int count = launch ? 3 : 1;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 point = center + normal * side * radius * Range(.86f, 1.04f) + axis * Range(-8, 8);
                Vector2 velocity = normal * side * Range(130, 285) + axis * Range(-55, 75);
                AddFragment(point, velocity, time, i % 3 == 0 ? Ember : i % 2 == 0 ? Scarlet : Crimson);
            }
        }
    }

    private void AddFragment(Vector2 point, Vector2 velocity, float time, Color color)
    {
        fragments.Add(new Fragment
        {
            Position = point,
            Velocity = velocity,
            Born = time,
            Lifetime = Range(.28f, .48f),
            Size = Range(4, 11),
            Rotation = Range(0, 180),
            Spin = Range(-480, 480),
            Color = color
        });
    }

    private float Range(float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }

    private static Vector2 ClipSpan(Vector2 center, Vector2 axis)
    {
        float min = -1500;
        float max = 1500;
        ClipAxis(center.x, axis.x, ArenaWidth, ref min, ref max);
        ClipAxis(center.y, axis.y, ArenaHeight, ref min, ref max);
        return new Vector2(min, max);
    }

    private static void ClipAxis(float origin, float direction, float limit, ref float min, ref float max)
    {
        if (Mathf.Abs(direction) < .0001f)
            return;
        float a = -origin / direction;
        float b = (limit - origin) / direction;
        min = Mathf.Max(min, Mathf.Min(a, b));
        max = Mathf.Min(max, Mathf.Max(a, b));
    }

    public void Step(float time)
    {
        for (int i = fragments.Count - 1; i >= 0; i--)
            if (time - fragments[i].Born >= fragments[i].Lifetime)
                fragments.RemoveAt(i);
    }

    public void DrawFragments(float time)
    {
        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        foreach (Fragment fragment in fragments)
        {
            float elapsed = time - fragment.Born;
            float fade = Mathf.Clamp01(1 - elapsed / fragment.Lifetime);
            if (fade <= 0)
                continue;

            // The shards travel outward quickly, then slow, shrink and fade.
            float travel = (1 - Mathf.Exp(-3 * elapsed)) / 3;
            Vector2 point = fragment.Position + fragment.Velocity * travel;
            float size = fragment.Size * Mathf.Lerp(.25f, 1, fade);
            float angle = fragment.Rotation + fragment.Spin * elapsed;
            GUI.matrix = previousMatrix * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, angle), Vector3.one)
                * Matrix4x4.Translate(-point);
            Color color = fragment.Color;
            color.a = fade * fade;
            GUI.color = new Color(color.r, color.g, color.b, color.a * .16f);
            GUI.DrawTexture(new Rect(point.x - size, point.y - size, size * 2, size * 2), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(point.x - size / 2, point.y - size / 2, size, size), Texture2D.whiteTexture);
        }
        GUI.matrix = previousMatrix;
        GUI.color = previousColor;
    }

    private static Texture2D MakeTexture(string name, Color32[] pixels)
    {
        var texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static void BuildPixels(float angle, out Color32[] active, out Color32[] warning)
    {
        active = new Color32[TextureWidth * TextureHeight];
        warning = new Color32[active.Length];

        // Precompute the cross-section so creating angled strips stays cheap.
        int levels = (int)GlowWidth * 2 + 1;
        var activeColors = new Color32[levels];
        var warningColors = new Color32[levels];
        for (int i = 0; i < levels; i++)
        {
            float distance = i / 2f;
            activeColors[i] = ActiveColor(distance);
            warningColors[i] = WarningColor(distance);
        }

        float radians = angle * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);
        for (int y = 0; y < TextureHeight; y++)
        {
            // Texture rows start at the bottom, while the game uses downward Y.
            float localY = ArenaHeight - (y + .5f) * 2;
            float distanceAcross = sin * (ArenaWidth - 1) + cos * localY;
            float distanceAlong = cos * (1 - ArenaWidth) + sin * localY;
            for (int x = 0; x < TextureWidth; x++)
            {
                float distance = Mathf.Abs(distanceAcross);
                if (distance <= GlowWidth)
                {
                    int level = Mathf.Min(levels - 1, Mathf.RoundToInt(distance * 2));
                    int index = y * TextureWidth + x;
                    active[index] = activeColors[level];
                    warning[index] = warningColors[level];
                    if (distance >= 27 && distance < HalfBeamWidth)
                    {
                        // Regular short gaps make the thin warning rails easy to read.
                        if (Mathf.Repeat(distanceAlong, 54) > 36)
                            warning[index].a = (byte)(warning[index].a / 4);
                    }
                    if (distance > 12 && distance < 24 &&
                        Mathf.Repeat(distanceAlong + distance * .65f, 38) < 3)
                        active[index] = Color32.Lerp(active[index], (Color32)Scarlet, .35f);
                }
                distanceAcross -= sin * 2;
                distanceAlong += cos * 2;
            }
        }
    }

    private static Color ActiveColor(float distance)
    {
        if (distance > HalfBeamWidth)
        {
            float falloff = Mathf.Clamp01(1 - (distance - HalfBeamWidth) / (GlowWidth - HalfBeamWidth));
            return new Color(Crimson.r, Crimson.g, Crimson.b, .3f * falloff * falloff);
        }
        if (distance < 4)
            return new Color(1, .66f, .58f);
        if (distance < 10)
            return Scarlet;
        if (distance >= 26 && distance < 29)
            return Ember;
        if (distance >= 29)
            return Scarlet;
        return Color.Lerp(new Color(.68f, .025f, .06f), Crimson, distance / HalfBeamWidth);
    }

    private static Color WarningColor(float distance)
    {
        if (distance > HalfBeamWidth)
            return Color.clear;
        if (distance < 2 || distance >= 28)
            return new Color(Scarlet.r, Scarlet.g, Scarlet.b, .88f);
        return new Color(Crimson.r, Crimson.g, Crimson.b, .17f);
    }
}
