using System.Collections.Generic;
using UnityEngine;

// Procedural artwork and beat-synchronised attacks for the stage boss.
internal sealed class OrbitBreakBoss
{
    private static readonly Color Violet = new Color(.73f, .28f, 1f);
    private static readonly Color Lavender = new Color(.91f, .72f, 1f);
    private static readonly Color Joint = new Color(.36f, .22f, .64f);
    private static readonly Color Interior = new Color(.09f, .06f, .22f);
    private static readonly Color Iris = new Color(.38f, .95f, 1f);
    private static readonly float[] JointRadii = { 19f, 25f, 19f, 31f };

    private struct Bullet
    {
        public Vector2 Position;
        public Vector2 Velocity;
    }

    private readonly List<Bullet> bullets = new List<Bullet>();
    private readonly Texture2D shell = CreateRadialTexture("Boss shell", 6, .78f);
    private readonly Texture2D gear = CreateRadialTexture("Boss articulated joint", 10, .48f, true);
    private readonly Texture2D disc = CreateRadialTexture("Boss disc", 0, 0);
    private readonly Texture2D ring = CreateRadialTexture("Boss ring", 0, .72f);
    private readonly Texture2D diamond = CreateRadialTexture("Boss lens", 4, 0);
    private float fireTime = -1;
    private Vector2 volleyTarget;

    public void Reset()
    {
        bullets.Clear();
        fireTime = -1;
    }

    public void Dispose()
    {
        Object.Destroy(shell);
        Object.Destroy(gear);
        Object.Destroy(disc);
        Object.Destroy(ring);
        Object.Destroy(diamond);
    }

    private static Vector2 Center(float time)
    {
        return new Vector2(500 + 25 * Mathf.Sin(time * .65f), 120 + 6 * Mathf.Sin(time * 4 * Mathf.PI));
    }

    private static Vector2 ArmJoint(float time, int side, int index)
    {
        float phase = time * 2 * Mathf.PI;
        Vector2 center = Center(time);
        float wave = Mathf.Sin(phase - index * .75f);
        switch (index)
        {
            case 0: return center + new Vector2(side * 94, -12 + wave * 5);
            case 1: return center + new Vector2(side * 153, -48 + wave * 12);
            case 2: return center + new Vector2(side * 217, -6 + wave * 17);
            default: return center + new Vector2(side * 277, 47 + wave * 22);
        }
    }

    public void ScheduleVolley(int beat, Vector2 player)
    {
        if (beat < 12 || beat > 60 || (beat - 12) % 8 != 0)
            return;

        volleyTarget = player;
        fireTime = (beat + 1) * .5f;
    }

    public void Step(float time, float deltaTime)
    {
        if (fireTime >= 0 && time >= fireTime)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 origin = ArmJoint(time, side, 3);
                Vector2 direction = volleyTarget - origin;
                float angle = Mathf.Atan2(direction.y, direction.x);
                float speed = time >= 20 ? 230 : 175;
                int spread = time >= 20 ? 3 : 2;
                for (int i = -spread; i <= spread; i++)
                {
                    float ray = angle + i * .21f;
                    bullets.Add(new Bullet
                    {
                        Position = origin,
                        Velocity = new Vector2(Mathf.Cos(ray), Mathf.Sin(ray)) * speed
                    });
                }
            }
            fireTime = -1;
        }

        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            Bullet bullet = bullets[i];
            bullet.Position += bullet.Velocity * deltaTime;
            Vector2 p = bullet.Position;
            if (p.x < -30 || p.x > 1030 || p.y < -30 || p.y > 590)
                bullets.RemoveAt(i);
            else
                bullets[i] = bullet;
        }
    }

    public bool HitsPlayer(float time, Vector2 player)
    {
        if (TouchesSquare(player, Center(time), 55))
            return true;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < JointRadii.Length; i++)
            {
                if (TouchesSquare(player, ArmJoint(time, side, i), JointRadii[i] - 3))
                    return true;
            }
        }

        foreach (Bullet bullet in bullets)
            if (TouchesSquare(player, bullet.Position, 8))
                return true;

        return false;
    }

    private static bool TouchesSquare(Vector2 player, Vector2 center, float radius)
    {
        Vector2 delta = center - player;
        float x = Mathf.Max(0, Mathf.Abs(delta.x) - 9);
        float y = Mathf.Max(0, Mathf.Abs(delta.y) - 9);
        return x * x + y * y <= radius * radius;
    }

    public void Draw(float time, bool preview)
    {
        Color previousColor = GUI.color;
        Vector2 center = Center(time);
        float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Cos(time * 4 * Mathf.PI)), 8);

        // Linked arms with rotating hollow joints and illuminated claw grips.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 previous = center;
            for (int i = 0; i < JointRadii.Length; i++)
            {
                Vector2 point = ArmJoint(time, side, i);
                DrawLine(previous, point, 12, Joint);
                DrawLine(previous, point, 3, Violet);
                previous = point;
            }

            for (int i = 0; i < JointRadii.Length; i++)
            {
                Vector2 point = ArmJoint(time, side, i);
                float radius = JointRadii[i];
                DrawShape(disc, point, radius - 2, Interior);
                DrawShape(gear, point, radius, Violet, side * time * (i + 1) * 25);
                DrawShape(ring, point, radius * .44f, Lavender);
                DrawShape(diamond, point, radius * .22f, Iris);
            }

            Vector2 hand = ArmJoint(time, side, 3);
            float open = 7 + pulse * 5;
            for (int claw = -1; claw <= 1; claw += 2)
            {
                Vector2 knuckle = hand + new Vector2(side * 22, claw * 20);
                Vector2 tip = hand + new Vector2(side * (40 + open), claw * (11 + open));
                DrawLine(hand, knuckle, 9, Violet);
                DrawLine(knuckle, tip, 7, Lavender);
            }

            if (!preview && fireTime >= 0)
            {
                float charge = Mathf.Clamp01(1 - (fireTime - time) * 2);
                DrawShape(ring, hand, 38 + charge * 8, new Color(1, .7f, .95f, .9f));
                DrawLine(hand, volleyTarget, 2, new Color(.9f, .56f, 1, .2f + charge * .3f));
            }
        }

        // Hexagonal shell, suspended inner lens and three luminous panels.
        DrawShape(disc, center, 63, Interior);
        DrawShape(shell, center, 76, Violet, 30);
        DrawShape(shell, center, 67, Lavender, -time * 16);
        DrawShape(diamond, center, 34 + pulse * 4, Joint);
        DrawShape(diamond, center, 21 + pulse * 3, Iris);
        DrawShape(diamond, center, 9, Interior);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 120 - 90) * Mathf.Deg2Rad;
            Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 54;
            DrawShape(diamond, point, 7 + pulse * 2, Lavender, i * 120);
        }

        foreach (Bullet bullet in bullets)
        {
            DrawShape(diamond, bullet.Position, 10, Violet, 45);
            DrawShape(disc, bullet.Position, 4, Lavender);
        }
        GUI.color = previousColor;
    }

    private static void DrawShape(Texture2D texture, Vector2 point, float radius,
        Color color, float rotation = 0)
    {
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, rotation), Vector3.one)
            * Matrix4x4.Translate(-point);
        GUI.color = color;
        GUI.DrawTexture(new Rect(point.x - radius, point.y - radius, radius * 2, radius * 2), texture);
        GUI.matrix = previous;
    }

    private static void DrawLine(Vector2 start, Vector2 end, float width, Color color)
    {
        Vector2 delta = end - start;
        Matrix4x4 previous = GUI.matrix;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        GUI.matrix = previous * Matrix4x4.TRS(start, Quaternion.Euler(0, 0, angle), Vector3.one)
            * Matrix4x4.Translate(-start);
        GUI.color = color;
        GUI.DrawTexture(new Rect(start.x, start.y - width / 2, delta.magnitude, width), Texture2D.whiteTexture);
        GUI.matrix = previous;
    }

    // Generate reusable antialiased masks instead of requiring imported artwork.
    private static Texture2D CreateRadialTexture(string name, int sides, float hole, bool teeth = false)
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = name;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 point = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
                float radius = point.magnitude;
                float angle = Mathf.Atan2(point.y, point.x);
                float outer = .97f;
                if (teeth)
                    outer = Mathf.Cos(angle * sides) >= .1f ? .97f : .79f;
                else if (sides > 2)
                {
                    float sector = 2 * Mathf.PI / sides;
                    float localAngle = Mathf.Repeat(angle + (sides == 4 ? sector : sector / 2), sector) - sector / 2;
                    outer *= Mathf.Cos(sector / 2) / Mathf.Cos(localAngle);
                }
                float distance = hole > 0 ? Mathf.Min(outer - radius, radius - hole) : outer - radius;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(distance * size / 2 + .5f) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
