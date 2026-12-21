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
    private static readonly float[] RushStarts = { 2.5f, 18.5f };
    private static readonly float[] CannonStarts = { 8f, 24f };
    private const float RushDuration = 1.5f;
    private const float RushWarning = 1f;
    private const float RushRecovery = 1f;
    private const int RushBursts = 12;
    private const float CannonInterval = .5f;
    private const float HeavyRadius = 35f;
    private const float RushY = 278f;

    private struct Bullet
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Radius;
        public bool Heavy;
        public float Age;
    }

    private readonly struct BossPose
    {
        public readonly Vector2 Center;
        public readonly float Angle;
        public readonly float Scale;

        public BossPose(Vector2 center, float angle = 0, float scale = 1)
        {
            Center = center;
            Angle = angle;
            Scale = scale;
        }

        public Vector2 Direction(Vector2 local)
        {
            float angle = Angle * Mathf.Deg2Rad;
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            return new Vector2(local.x * c - local.y * s, local.x * s + local.y * c) * Scale;
        }

        public Vector2 Point(Vector2 local)
        {
            return Center + Direction(local);
        }
    }

    private readonly List<Bullet> bullets = new List<Bullet>();
    private readonly Texture2D shell = CreateRadialTexture("Boss shell", 6, .78f);
    private readonly Texture2D gear = CreateRadialTexture("Boss articulated joint", 10, .48f, true);
    private readonly Texture2D disc = CreateRadialTexture("Boss disc", 0, 0);
    private readonly Texture2D ring = CreateRadialTexture("Boss ring", 0, .72f);
    private readonly Texture2D diamond = CreateRadialTexture("Boss lens", 4, 0);
    private readonly Texture2D trail = CreateTrailTexture();
    private float fireTime = -1;
    private float previousTime;
    private Vector2 volleyTarget;

    public void Reset()
    {
        bullets.Clear();
        fireTime = -1;
        previousTime = 0;
    }

    public void Dispose()
    {
        Object.Destroy(shell);
        Object.Destroy(gear);
        Object.Destroy(disc);
        Object.Destroy(ring);
        Object.Destroy(diamond);
        Object.Destroy(trail);
    }

    private static Vector2 HomeCenter(float time)
    {
        return new Vector2(500 + 25 * Mathf.Sin(time * .65f), 120 + 6 * Mathf.Sin(time * 4 * Mathf.PI));
    }

    private static BossPose PoseAt(float time, bool preview = false)
    {
        if (!preview)
        {
            foreach (float start in RushStarts)
            {
                float elapsed = time - start;
                if (elapsed < -RushWarning || elapsed >= RushDuration + RushRecovery)
                    continue;

                Vector2 left = new Vector2(-240, RushY);
                Vector2 right = new Vector2(1240, RushY);
                if (elapsed < 0)
                {
                    float progress = Mathf.SmoothStep(0, 1, (elapsed + RushWarning) / RushWarning);
                    return new BossPose(Vector2.Lerp(HomeCenter(time), left, progress),
                        0, Mathf.Lerp(1, .8f, progress));
                }

                if (elapsed < RushDuration)
                {
                    float progress = elapsed / RushDuration;
                    return new BossPose(Vector2.Lerp(left, right, progress), progress * 720, .8f);
                }

                float recovery = Mathf.SmoothStep(0, 1, (elapsed - RushDuration) / RushRecovery);
                return new BossPose(Vector2.Lerp(right, HomeCenter(time), recovery), 0,
                    Mathf.Lerp(.8f, 1, recovery));
            }
        }

        return new BossPose(HomeCenter(time));
    }

    private static Vector2 ArmJoint(BossPose pose, float time, int side, int index)
    {
        float phase = time * 2 * Mathf.PI;
        float wave = Mathf.Sin(phase - index * .75f);
        switch (index)
        {
            case 0: return pose.Point(new Vector2(side * 94, -12 + wave * 5));
            case 1: return pose.Point(new Vector2(side * 153, -48 + wave * 12));
            case 2: return pose.Point(new Vector2(side * 217, -6 + wave * 17));
            default: return pose.Point(new Vector2(side * 277, 47 + wave * 22));
        }
    }

    public bool IsSpecialAttack(float time)
    {
        foreach (float start in RushStarts)
            if (time >= start - RushWarning && time < start + RushDuration + RushRecovery)
                return true;

        foreach (float start in CannonStarts)
            if (time >= start - 1 && time < start + 3 * CannonInterval)
                return true;

        return false;
    }

    public void ScheduleVolley(int beat, Vector2 player)
    {
        if (beat < 12 || beat > 60 || (beat - 12) % 8 != 0)
            return;

        float scheduledTime = (beat + 1) * .5f;
        if (IsSpecialAttack(beat * .5f) || IsSpecialAttack(scheduledTime))
            return;

        volleyTarget = player;
        fireTime = scheduledTime;
    }

    public void Step(float time, float deltaTime)
    {
        // Each burst is tied to a fixed musical time, even during a slow frame.
        foreach (float start in RushStarts)
        {
            for (int i = 0; i < RushBursts; i++)
            {
                float burstTime = start + (i + .5f) * RushDuration / RushBursts;
                if (previousTime < burstTime && time >= burstTime)
                    EmitRushBurst(burstTime, i);
            }
        }

        foreach (float start in CannonStarts)
        {
            for (int i = 0; i < 3; i++)
            {
                float shotTime = start + i * CannonInterval;
                if (previousTime < shotTime && time >= shotTime)
                    FireHeavyCannon(shotTime, i);
            }
        }
        previousTime = time;

        if (fireTime >= 0 && time >= fireTime)
        {
            BossPose pose = PoseAt(fireTime);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 origin = ArmJoint(pose, fireTime, side, 3);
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
                        Velocity = new Vector2(Mathf.Cos(ray), Mathf.Sin(ray)) * speed,
                        Radius = 8
                    });
                }
            }
            fireTime = -1;
        }

        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            Bullet bullet = bullets[i];
            bullet.Position += bullet.Velocity * deltaTime;
            bullet.Age += deltaTime;
            Vector2 p = bullet.Position;
            float margin = bullet.Radius + 30;
            if (p.x < -margin || p.x > 1000 + margin || p.y < -margin || p.y > 560 + margin)
                bullets.RemoveAt(i);
            else
                bullets[i] = bullet;
        }
    }

    private void EmitRushBurst(float time, int burst)
    {
        BossPose pose = PoseAt(time);
        // Throw two small projectiles backwards as the boss spins past.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 origin = ArmJoint(pose, time, side, 1);
            if (origin.x < -15 || origin.x > 1015 || origin.y < -15 || origin.y > 575)
                continue;

            float angle = (157 + side * (25 + (burst % 3) * 10)) * Mathf.Deg2Rad;
            bullets.Add(new Bullet
            {
                Position = origin,
                Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 190,
                Radius = 9
            });
        }
    }

    private static Vector2 CannonMount(int index)
    {
        return new Vector2((index - 1) * 43, index == 1 ? 83 : 72);
    }

    private static float CannonAngle(int index)
    {
        return 90 + (1 - index) * 16;
    }

    private static Vector2 CannonDirection(int index)
    {
        float angle = CannonAngle(index) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private void FireHeavyCannon(float time, int index)
    {
        BossPose pose = PoseAt(time);
        Vector2 direction = CannonDirection(index);
        bullets.Add(new Bullet
        {
            Position = pose.Point(CannonMount(index) + direction * 26),
            Velocity = pose.Direction(direction).normalized * 255,
            Radius = HeavyRadius,
            Heavy = true
        });
    }

    public bool HitsPlayer(float time, Vector2 player)
    {
        BossPose pose = PoseAt(time);
        if (TouchesSquare(player, pose.Center, 55 * pose.Scale))
            return true;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < JointRadii.Length; i++)
            {
                if (TouchesSquare(player, ArmJoint(pose, time, side, i), (JointRadii[i] - 3) * pose.Scale))
                    return true;
            }
        }

        for (int i = 0; i < 3; i++)
            if (TouchesSquare(player, pose.Point(CannonMount(i)), 20 * pose.Scale))
                return true;

        foreach (Bullet bullet in bullets)
            if (TouchesSquare(player, bullet.Position, bullet.Radius))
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
        BossPose pose = PoseAt(time, preview);
        Vector2 center = pose.Center;
        float scale = pose.Scale;
        float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Cos(time * 4 * Mathf.PI)), 8);

        if (!preview)
            DrawAttackWarnings(time, pose);

        // Linked arms with rotating hollow joints and illuminated claw grips.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 previous = center;
            for (int i = 0; i < JointRadii.Length; i++)
            {
                Vector2 point = ArmJoint(pose, time, side, i);
                DrawLine(previous, point, 12 * scale, Joint);
                DrawLine(previous, point, 3 * scale, Violet);
                previous = point;
            }

            for (int i = 0; i < JointRadii.Length; i++)
            {
                Vector2 point = ArmJoint(pose, time, side, i);
                float radius = JointRadii[i] * scale;
                DrawShape(disc, point, radius - 2, Interior);
                DrawShape(gear, point, radius, Violet, pose.Angle + side * time * (i + 1) * 25);
                DrawShape(ring, point, radius * .44f, Lavender);
                DrawShape(diamond, point, radius * .22f, Iris, pose.Angle);
            }

            Vector2 hand = ArmJoint(pose, time, side, 3);
            float open = 7 + pulse * 5;
            for (int claw = -1; claw <= 1; claw += 2)
            {
                Vector2 knuckle = hand + pose.Direction(new Vector2(side * 22, claw * 20));
                Vector2 tip = hand + pose.Direction(new Vector2(side * (40 + open), claw * (11 + open)));
                DrawLine(hand, knuckle, 9 * scale, Violet);
                DrawLine(knuckle, tip, 7 * scale, Lavender);
            }

            if (!preview && fireTime >= 0)
            {
                float charge = Mathf.Clamp01(1 - (fireTime - time) * 2);
                DrawShape(ring, hand, 38 + charge * 8, new Color(1, .7f, .95f, .9f));
                DrawLine(hand, volleyTarget, 2, new Color(.9f, .56f, 1, .2f + charge * .3f));
            }
        }

        // Hexagonal shell, suspended inner lens and three luminous panels.
        DrawShape(disc, center, 63 * scale, Interior);
        DrawShape(shell, center, 76 * scale, Violet, pose.Angle + 30);
        DrawShape(shell, center, 67 * scale, Lavender, pose.Angle - time * 16);
        DrawShape(diamond, center, (34 + pulse * 4) * scale, Joint, pose.Angle);
        DrawShape(diamond, center, (21 + pulse * 3) * scale, Iris, pose.Angle);
        DrawShape(diamond, center, 9 * scale, Interior, pose.Angle);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 120 - 90) * Mathf.Deg2Rad;
            Vector2 point = pose.Point(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 54);
            DrawShape(diamond, point, (7 + pulse * 2) * scale, Lavender, pose.Angle + i * 120);
        }

        for (int i = 0; i < 3; i++)
            DrawCannon(time, pose, i, preview);

        foreach (Bullet bullet in bullets)
            DrawBulletTrail(bullet);

        foreach (Bullet bullet in bullets)
        {
            if (bullet.Heavy)
            {
                DrawShape(disc, bullet.Position, bullet.Radius + 7, new Color(.73f, .28f, 1, .22f));
                DrawShape(disc, bullet.Position, bullet.Radius, Violet);
                DrawShape(ring, bullet.Position, bullet.Radius * .77f, Lavender);
                DrawShape(disc, bullet.Position, bullet.Radius * .49f, Interior);
                DrawShape(diamond, bullet.Position, bullet.Radius * .32f, Iris, time * 120);
            }
            else
            {
                DrawShape(diamond, bullet.Position, bullet.Radius + 2, Violet, 45);
                DrawShape(disc, bullet.Position, bullet.Radius * .5f, Lavender);
            }
        }
        GUI.color = previousColor;
    }

    private void DrawBulletTrail(Bullet bullet)
    {
        float duration = bullet.Heavy ? .46f : .21f;
        float length = bullet.Velocity.magnitude * Mathf.Min(bullet.Age, duration);
        if (length < 1)
            return;

        Vector2 tail = bullet.Position - bullet.Velocity.normalized * length;
        float width = bullet.Radius * (bullet.Heavy ? 2.2f : 1.8f);
        DrawLine(tail, bullet.Position, width, new Color(Violet.r, Violet.g, Violet.b, .55f), trail);
        Vector2 core = Vector2.Lerp(tail, bullet.Position, .18f);
        DrawLine(core, bullet.Position, width * .46f, new Color(Lavender.r, Lavender.g, Lavender.b, .9f), trail);
    }

    private static float CannonCharge(float time, int index)
    {
        foreach (float start in CannonStarts)
        {
            float remaining = start + index * CannonInterval - time;
            if (remaining > 0 && remaining <= 1)
                return 1 - remaining;
        }
        return 0;
    }

    private static float CannonRecoil(float time, int index)
    {
        foreach (float start in CannonStarts)
        {
            float elapsed = time - (start + index * CannonInterval);
            if (elapsed >= 0 && elapsed < .18f)
                return 1 - elapsed / .18f;
        }
        return 0;
    }

    private void DrawAttackWarnings(float time, BossPose pose)
    {
        foreach (float start in RushStarts)
        {
            float remaining = start - time;
            if (remaining <= 0 || remaining > RushWarning)
                continue;

            float charge = 1 - remaining / RushWarning;
            DrawRectangle(new Vector2(500, RushY), 1000, 74, new Color(.73f, .28f, 1, .12f + .12f * charge));
            DrawRectangle(new Vector2(500, RushY - 37), 1000, 2, Violet);
            DrawRectangle(new Vector2(500, RushY + 37), 1000, 2, Violet);
            for (float x = 36; x < 1000; x += 90)
            {
                DrawLine(new Vector2(x, RushY - 13), new Vector2(x + 15, RushY), 3, Lavender);
                DrawLine(new Vector2(x + 15, RushY), new Vector2(x, RushY + 13), 3, Lavender);
            }
        }

        for (int i = 0; i < 3; i++)
        {
            float charge = CannonCharge(time, i);
            if (charge <= 0)
                continue;

            Vector2 direction = pose.Direction(CannonDirection(i)).normalized;
            Vector2 muzzle = pose.Point(CannonMount(i) + CannonDirection(i) * 26);
            float distance = (560 - muzzle.y) / Mathf.Max(.1f, direction.y);
            DrawLine(muzzle, muzzle + direction * distance, HeavyRadius * 2,
                new Color(.73f, .28f, 1, .06f + .13f * charge));
            DrawLine(muzzle, muzzle + direction * distance, 2, new Color(.91f, .72f, 1, .8f));
        }
    }

    private void DrawCannon(float time, BossPose pose, int index, bool preview)
    {
        float charge = preview ? 0 : CannonCharge(time, index);
        float recoil = preview ? 0 : CannonRecoil(time, index);
        Vector2 direction = CannonDirection(index);
        Vector2 local = CannonMount(index) - direction * (12 * recoil);
        Vector2 center = pose.Point(local);
        Vector2 muzzle = pose.Point(local + direction * 24);
        float rotation = pose.Angle + CannonAngle(index) - 90;
        float scale = pose.Scale;
        Color light = Color.Lerp(Lavender, Color.white, charge);

        DrawRectangle(center, 35 * scale, 48 * scale, Joint, rotation);
        DrawRectangle(center, 29 * scale, 42 * scale, Violet, rotation);
        DrawRectangle(center, 20 * scale, 34 * scale, Interior, rotation);
        DrawRectangle(muzzle, 40 * scale, 11 * scale, light, rotation);
        DrawRectangle(muzzle, 24 * scale, 5 * scale, Interior, rotation);
        if (charge > 0 || recoil > 0)
            DrawShape(disc, muzzle, (10 + 15 * Mathf.Max(charge, recoil)) * scale,
                new Color(.91f, .72f, 1, .55f + .35f * charge));
    }

    private static void DrawRectangle(Vector2 point, float width, float height, Color color, float rotation = 0)
    {
        Matrix4x4 previous = GUI.matrix;
        if (rotation != 0)
            GUI.matrix = previous * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, rotation), Vector3.one)
                * Matrix4x4.Translate(-point);
        GUI.color = color;
        GUI.DrawTexture(new Rect(point.x - width / 2, point.y - height / 2, width, height),
            Texture2D.whiteTexture);
        GUI.matrix = previous;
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

    private static void DrawLine(Vector2 start, Vector2 end, float width, Color color, Texture2D texture = null)
    {
        Vector2 delta = end - start;
        Matrix4x4 previous = GUI.matrix;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        GUI.matrix = previous * Matrix4x4.TRS(start, Quaternion.Euler(0, 0, angle), Vector3.one)
            * Matrix4x4.Translate(-start);
        GUI.color = color;
        GUI.DrawTexture(new Rect(start.x, start.y - width / 2, delta.magnitude, width),
            texture != null ? texture : Texture2D.whiteTexture);
        GUI.matrix = previous;
    }

    private static Texture2D CreateTrailTexture()
    {
        const int width = 128;
        const int height = 32;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Projectile light trail",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (int x = 0; x < width; x++)
        {
            float progress = x / (width - 1f);
            float taper = Mathf.Lerp(.04f, .98f, Mathf.Pow(progress, .7f));
            for (int y = 0; y < height; y++)
            {
                float cross = Mathf.Abs((y + .5f) / height * 2 - 1);
                float feather = Mathf.Clamp01((taper - cross) * 3);
                float opacity = Mathf.Pow(progress, 1.45f) * feather * feather;
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(opacity * 255));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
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
