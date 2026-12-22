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
    public const float IntroDuration = 2f;
    public const float DefeatDuration = 3f;
    public const float DefeatClearTime = 2.5f;
    public const float CoreBreakTime = 2f;
    public static readonly IReadOnlyList<float> DefeatImpactTimes = new float[] { 0, .5f, 1, 1.5f, CoreBreakTime };
    private const float RushDuration = 1.5f;
    private const float RushWarning = 1f;
    private const float RushRecovery = 1f;
    private const int RushBursts = 12;
    private const float CannonInterval = .5f;
    private const int CannonShotsPerDirection = 3;
    private const int CannonDirectionCount = 3;
    private const int CannonVolleyCount = CannonShotsPerDirection * CannonDirectionCount;
    private const float CannonGroupInterval = 2f;
    private const float CannonTurnHold = .18f;
    private const float CannonAimLockTime = .18f;
    private const float CannonInitialSpinLead = .58f;
    private const float CannonLastShotOffset =
        (CannonDirectionCount - 1) * CannonGroupInterval + (CannonShotsPerDirection - 1) * CannonInterval;
    private static readonly float[] CannonSweepOffsets = { 0, 15, -34 };
    private const float CannonDeployTime = .3f;
    private const float CannonRetractTime = .25f;
    private const float CannonHoldAfterLastShot = .2f;
    private const float CannonRecoilDuration = .18f;
    private const float HeavyRadius = 35f;
    private const float HeavySpeed = 528f;
    private const float RailTrailDuration = .56f;
    private const float RailSegmentLength = 32f;
    private const float RailFragmentInterval = 38f;
    private const float RushY = 278f;
    public static readonly IReadOnlyList<float> CannonVolleyTimes = BuildCannonVolleyTimes();

    private struct Bullet
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Radius;
        public bool Heavy;
        public float Age;
        public float NextFragmentDistance;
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
    private readonly Texture2D railSegment = CreateRailSegmentTexture();
    private float fireTime = -1;
    private float previousTime;
    private Vector2 volleyTarget;

    public void Reset()
    {
        bullets.Clear();
        fireTime = -1;
        previousTime = 0;
    }

    public void BeginDefeat()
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
        Object.Destroy(trail);
        Object.Destroy(railSegment);
    }

    private static float[] BuildCannonVolleyTimes()
    {
        var times = new float[CannonStarts.Length * CannonVolleyCount];
        for (int attack = 0; attack < CannonStarts.Length; attack++)
            for (int direction = 0; direction < CannonDirectionCount; direction++)
                for (int shot = 0; shot < CannonShotsPerDirection; shot++)
                    times[attack * CannonVolleyCount + direction * CannonShotsPerDirection + shot] =
                        CannonStarts[attack] + direction * CannonGroupInterval + shot * CannonInterval;
        return times;
    }

    private static float CannonRetractAt(float start)
    {
        return start + CannonLastShotOffset + CannonHoldAfterLastShot;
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

    private static BossPose CannonBodyPoseAt(float time, bool preview = false)
    {
        BossPose pose = PoseAt(time, preview);
        // Only the central body and its fixed cannons perform the aiming turn.
        float turn = preview ? 0 : CannonAimOffset(time) + CannonSpinOffset(time);
        return new BossPose(pose.Center, pose.Angle + turn, pose.Scale);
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
            if (time >= start - 1 && time < CannonRetractAt(start) + CannonRetractTime)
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

    public void Step(float time, float deltaTime, OrbitBreakLaserEffects effects = null, BeatRushScreenShake shake = null)
    {
        // Each burst is tied to a fixed musical time, even during a slow frame.
        foreach (float start in RushStarts)
        {
            if (previousTime < start && time >= start)
                shake?.Kick(start + IntroDuration, 5f, .18f);
            for (int i = 0; i < RushBursts; i++)
            {
                float burstTime = start + (i + .5f) * RushDuration / RushBursts;
                if (previousTime < burstTime && time >= burstTime)
                    EmitRushBurst(burstTime, i);
            }
        }

        foreach (float shotTime in CannonVolleyTimes)
        {
            if (previousTime < shotTime && time >= shotTime)
            {
                shake?.Kick(shotTime + IntroDuration, 10.5f, .23f);
                for (int cannon = 0; cannon < 3; cannon++)
                    FireHeavyCannon(shotTime, cannon);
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
            if (bullet.Heavy && effects != null)
                EmitRailFragments(ref bullet, effects, time + IntroDuration);
            Vector2 p = bullet.Position;
            float margin = bullet.Radius + 30;
            if (bullet.Heavy)
                margin += bullet.Velocity.magnitude * RailTrailDuration;
            if (p.x < -margin || p.x > 1000 + margin || p.y < -margin || p.y > 560 + margin)
                bullets.RemoveAt(i);
            else
                bullets[i] = bullet;
        }
    }

    private static void EmitRailFragments(ref Bullet bullet, OrbitBreakLaserEffects effects, float time)
    {
        float travelled = bullet.Velocity.magnitude * bullet.Age;
        Vector2 direction = bullet.Velocity.normalized;
        while (bullet.NextFragmentDistance <= travelled)
        {
            Vector2 point = bullet.Position - direction * (travelled - bullet.NextFragmentDistance);
            effects.EmitRailFragments(point, direction, bullet.Radius, time, bullet.NextFragmentDistance == 0);
            bullet.NextFragmentDistance += RailFragmentInterval;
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

    private static float CannonAimOffset(float time)
    {
        foreach (float start in CannonStarts)
        {
            float elapsed = time - start;
            if (elapsed < 0 || time >= CannonRetractAt(start) + CannonRetractTime)
                continue;

            if (elapsed < CannonLastShotOffset)
            {
                int direction = Mathf.Min(Mathf.FloorToInt(elapsed / CannonGroupInterval), CannonDirectionCount - 1);
                float groupElapsed = elapsed - direction * CannonGroupInterval;
                float turnStart = (CannonShotsPerDirection - 1) * CannonInterval + CannonTurnHold;
                // Stay aimed in one direction for the full rhythmic three-shot group.
                if (direction == CannonDirectionCount - 1 || groupElapsed <= turnStart)
                    return CannonSweepOffsets[direction];

                float turn = (groupElapsed - turnStart) / (CannonGroupInterval - CannonAimLockTime - turnStart);
                return Mathf.SmoothStep(CannonSweepOffsets[direction], CannonSweepOffsets[direction + 1], turn);
            }

            float reset = (time - CannonRetractAt(start)) / CannonRetractTime;
            return Mathf.SmoothStep(CannonSweepOffsets[CannonDirectionCount - 1], 0, reset);
        }
        return 0;
    }

    private static float CannonSpinOffset(float time)
    {
        foreach (float start in CannonStarts)
        {
            float elapsed = time - start;
            if (elapsed < -CannonInitialSpinLead || elapsed >= CannonLastShotOffset)
                continue;

            // Turn the body once after deployment, then lock before firing.
            if (elapsed < 0)
                return Mathf.SmoothStep(0, 360,
                    (elapsed + CannonInitialSpinLead) / (CannonInitialSpinLead - CannonAimLockTime));

            int direction = Mathf.FloorToInt(elapsed / CannonGroupInterval);
            float groupElapsed = elapsed - direction * CannonGroupInterval;
            float turnStart = (CannonShotsPerDirection - 1) * CannonInterval + CannonTurnHold;
            if (direction < CannonDirectionCount - 1 && groupElapsed > turnStart)
                return Mathf.SmoothStep(0, 360,
                    (groupElapsed - turnStart) / (CannonGroupInterval - CannonAimLockTime - turnStart));
        }
        return 0;
    }

    private static Vector2 CannonMount(float time, int index)
    {
        return new Vector2((index - 1) * 43, index == 1 ? 83 : 72);
    }

    private static float CannonAngle(float time, int index)
    {
        // Barrels stay fixed relative to the body; BossPose supplies the rotation.
        return 90 + (1 - index) * 16;
    }

    private static Vector2 CannonDirection(float time, int index)
    {
        float angle = CannonAngle(time, index) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private static float CannonDeployment(float time, int index)
    {
        foreach (float start in CannonStarts)
        {
            float deployAt = start - 1 + index * .06f;
            float retractAt = CannonRetractAt(start);
            if (time < deployAt || time >= retractAt + CannonRetractTime)
                continue;

            if (time < retractAt)
                return PopProgress(time, deployAt, CannonDeployTime);

            return 1 - Mathf.SmoothStep(0, 1, (time - retractAt) / CannonRetractTime);
        }
        return 0;
    }

    private static Vector2 CannonLocalPosition(float time, int index, float deployment)
    {
        return CannonMount(time, index) * deployment - CannonDirection(time, index) * (12 * CannonRecoil(time));
    }

    private void FireHeavyCannon(float time, int index)
    {
        BossPose pose = CannonBodyPoseAt(time);
        Vector2 direction = CannonDirection(time, index);
        bullets.Add(new Bullet
        {
            Position = pose.Point(CannonMount(time, index) + direction * 26),
            Velocity = pose.Direction(direction).normalized * HeavySpeed,
            Radius = HeavyRadius,
            Heavy = true
        });
    }

    public bool HitsPlayer(float time, Vector2 player)
    {
        if (time < 0)
            return false;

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

        pose = CannonBodyPoseAt(time);
        for (int i = 0; i < 3; i++)
        {
            float deployment = CannonDeployment(time, i);
            if (deployment > 0 && TouchesSquare(player,
                pose.Point(CannonLocalPosition(time, i, deployment)), 20 * pose.Scale * deployment))
                return true;
        }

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

    private static float PopProgress(float elapsed, float start, float duration)
    {
        float progress = Mathf.Clamp01((elapsed - start) / duration);
        if (progress <= 0 || progress >= 1)
            return progress;
        float remaining = progress - 1;
        return 1 + 2.35f * remaining * remaining * remaining + 1.35f * remaining * remaining;
    }

    private static float ArmReveal(float elapsed, int side, int index)
    {
        float start = (side < 0 ? .5f : 1f) + index * .035f;
        return PopProgress(elapsed, start, .32f);
    }

    private static float ArmBreakTime(int side, int index)
    {
        return (side < 0 ? .5f : 1f) + (3 - index) * .055f;
    }

    private static float CannonBreakTime(int index)
    {
        return 1.5f + index * .085f;
    }

    private static float DefeatArmReveal(float introElapsed, int side, int index, float defeatElapsed)
    {
        if (defeatElapsed >= ArmBreakTime(side, index))
            return 0;
        return ArmReveal(introElapsed, side, index);
    }

    private static float DefeatCannonReveal(float defeatElapsed, int index)
    {
        if (defeatElapsed >= CannonBreakTime(index))
            return 0;
        return PopProgress(defeatElapsed, .08f + index * .055f, .25f);
    }

    private static Vector2 RevealedJoint(BossPose pose, float time, int side, int index, float elapsed)
    {
        return Vector2.LerpUnclamped(pose.Center, ArmJoint(pose, time, side, index),
            ArmReveal(elapsed, side, index));
    }

    public void Draw(float time, bool preview, float introElapsed = IntroDuration, float defeatElapsed = -1)
    {
        Color previousColor = GUI.color;
        bool appearing = introElapsed < IntroDuration;
        bool defeating = defeatElapsed >= 0;
        BossPose pose = PoseAt(time, preview || appearing);
        Vector2 center = pose.Center;
        float scale = pose.Scale;
        float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Cos(time * 4 * Mathf.PI)), 8);

        if (!preview && !appearing && !defeating)
            DrawAttackWarnings(time, CannonBodyPoseAt(time));

        // Linked arms with rotating hollow joints and illuminated claw grips.
        for (int side = -1; side <= 1; side += 2)
        {
            // The arm grows out from the core, joint by joint, on its own beat.
            Vector2 previous = center;
            for (int i = 0; i < JointRadii.Length; i++)
            {
                float reveal = DefeatArmReveal(introElapsed, side, i, defeatElapsed);
                if (reveal <= 0)
                    break;
                Vector2 point = RevealedJoint(pose, time, side, i, introElapsed);
                DrawLine(previous, point, 12 * scale * Mathf.Min(reveal, 1), Joint);
                DrawLine(previous, point, 3 * scale * Mathf.Min(reveal, 1), Violet);
                previous = point;
            }

            for (int i = 0; i < JointRadii.Length; i++)
            {
                float reveal = DefeatArmReveal(introElapsed, side, i, defeatElapsed);
                if (reveal <= 0)
                    continue;
                Vector2 point = RevealedJoint(pose, time, side, i, introElapsed);
                float radius = JointRadii[i] * scale * reveal;
                DrawShape(disc, point, radius * .9f, Interior);
                DrawShape(gear, point, radius, Violet, pose.Angle + side * time * (i + 1) * 25);
                DrawShape(ring, point, radius * .44f, Lavender);
                DrawShape(diamond, point, radius * .22f, Iris, pose.Angle);
            }

            float handReveal = DefeatArmReveal(introElapsed, side, 3, defeatElapsed);
            Vector2 hand = RevealedJoint(pose, time, side, 3, introElapsed);
            if (handReveal > 0)
            {
                float open = 7 + pulse * 5;
                for (int claw = -1; claw <= 1; claw += 2)
                {
                    Vector2 knuckle = hand + pose.Direction(new Vector2(side * 22, claw * 20)) * handReveal;
                    Vector2 tip = hand + pose.Direction(new Vector2(side * (40 + open), claw * (11 + open))) * handReveal;
                    DrawLine(hand, knuckle, 9 * scale * handReveal, Violet);
                    DrawLine(knuckle, tip, 7 * scale * handReveal, Lavender);
                }
            }

            if (!preview && !appearing && !defeating && fireTime >= 0)
            {
                float charge = Mathf.Clamp01(1 - (fireTime - time) * 2);
                DrawShape(ring, hand, 38 + charge * 8, new Color(1, .7f, .95f, .9f));
                DrawLine(hand, volleyTarget, 2, new Color(.9f, .56f, 1, .2f + charge * .3f));
            }
        }

        // Arms use the base pose above; the body and cannons share this turn.
        pose = CannonBodyPoseAt(time, preview || appearing);
        if (!preview && !appearing)
        {
            for (int i = 0; i < 3; i++)
            {
                float deployment = defeating ? DefeatCannonReveal(defeatElapsed, i) : CannonDeployment(time, i);
                if (deployment > 0)
                    DrawCannon(time, pose, i, deployment);
            }
        }

        if (!defeating || defeatElapsed < CoreBreakTime)
        {
            // Hexagonal shell, suspended inner lens and three luminous panels.
            float coreScale = scale;
            Color shellColor = Violet;
            if (defeating)
            {
                float destabilise = Mathf.Clamp01(defeatElapsed / CoreBreakTime);
                float flash = Mathf.Pow(Mathf.Max(0, Mathf.Sin(defeatElapsed * 20)), 6) * destabilise;
                coreScale *= 1 + .09f * flash;
                shellColor = Color.Lerp(Violet, Color.white, flash * .8f);
            }
            DrawShape(disc, center, 63 * coreScale, Interior);
            DrawShape(shell, center, 76 * coreScale, shellColor, pose.Angle + 30);
            DrawShape(shell, center, 67 * coreScale, Lavender, pose.Angle - time * 16);
            DrawShape(diamond, center, (34 + pulse * 4) * coreScale, Joint, pose.Angle);
            DrawShape(diamond, center, (21 + pulse * 3) * coreScale, Iris, pose.Angle);
            DrawShape(diamond, center, 9 * coreScale, Interior, pose.Angle);
            for (int i = 0; i < 3; i++)
            {
                float angle = (i * 120 - 90) * Mathf.Deg2Rad;
                Vector2 point = pose.Point(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 54);
                DrawShape(diamond, point, (7 + pulse * 2) * coreScale, Lavender, pose.Angle + i * 120);
            }
        }

        if (appearing)
            DrawIntroPulses(pose, introElapsed);
        if (defeating)
            DrawDefeatEffects(pose, time, defeatElapsed);

        foreach (Bullet bullet in bullets)
            DrawBulletTrail(bullet);

        foreach (Bullet bullet in bullets)
        {
            if (bullet.Heavy)
            {
                DrawShape(disc, bullet.Position, bullet.Radius + 7, new Color(.73f, .28f, 1, .22f));
                DrawShape(disc, bullet.Position, bullet.Radius, Violet);
                DrawShape(ring, bullet.Position, bullet.Radius * .88f, Lavender);
                Vector2 direction = bullet.Velocity.normalized;
                DrawLine(bullet.Position - direction * 28, bullet.Position + direction * 28,
                    bullet.Radius * 1.65f, Color.white, railSegment);
            }
            else
            {
                DrawShape(diamond, bullet.Position, bullet.Radius + 2, Violet, 45);
                DrawShape(disc, bullet.Position, bullet.Radius * .5f, Lavender);
            }
        }
        GUI.color = previousColor;
    }

    private void DrawDefeatEffects(BossPose pose, float combatTime, float elapsed)
    {
        BossPose armPose = PoseAt(combatTime);
        DrawExplosion(pose.Center, elapsed, 36, 0, false);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < JointRadii.Length; i++)
            {
                Vector2 point = ArmJoint(armPose, combatTime, side, i);
                DrawExplosion(point, elapsed - ArmBreakTime(side, i), JointRadii[i] * pose.Scale,
                    9 + (side + 1) * 4 + i, false);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            Vector2 point = pose.Point(CannonMount(combatTime, i));
            DrawExplosion(point, elapsed - CannonBreakTime(i), 27, 24 + i, false);
        }
        DrawExplosion(pose.Center, elapsed - CoreBreakTime, 76, 43, true);
    }

    private void DrawExplosion(Vector2 center, float age, float radius, int seed, bool core)
    {
        float lifetime = core ? .95f : .63f;
        if (age < 0 || age >= lifetime)
            return;

        float fade = 1 - age / lifetime;
        float spread = 1 - Mathf.Exp(-4.2f * age);
        float shockwave = radius * (.65f + (core ? 3.4f : 2.2f) * spread);
        DrawShape(ring, center, shockwave, new Color(Iris.r, Iris.g, Iris.b, .77f * fade * fade));
        DrawShape(ring, center, shockwave * .78f, new Color(Violet.r, Violet.g, Violet.b, .65f * fade));
        float flash = Mathf.Clamp01(1 - age / (core ? .18f : .11f));
        DrawShape(disc, center, radius * (1 + spread), new Color(1, 1, 1, .82f * flash));

        int count = core ? 42 : 9;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 137.508f + seed * 19) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float velocity = (core ? 230 : 95) + (i * 73 + seed * 13) % (core ? 310 : 135);
            float travel = radius * .2f + velocity * (1 - Mathf.Exp(-2.8f * age)) / 2.8f;
            Vector2 point = center + direction * travel;
            float size = (core ? 7 : 4) + (i * 17 + seed) % (core ? 11 : 7);
            Color color = i % 5 == 0 ? Color.white : i % 3 == 0 ? Iris : i % 2 == 0 ? Lavender : Violet;
            color.a = fade * fade;
            DrawShape(i % 3 == 0 ? disc : diamond, point, size * fade, color,
                seed * 17 + i * 29 + age * (i % 2 == 0 ? 260 : -260));
        }
    }

    private void DrawIntroPulses(BossPose pose, float elapsed)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float start = side < 0 ? .5f : 1f;
            float progress = (elapsed - start) / .35f;
            if (progress >= 0 && progress < 1)
            {
                Vector2 point = pose.Point(new Vector2(side * 68, -8));
                DrawShape(ring, point, Mathf.Lerp(14, 92, progress),
                    new Color(Lavender.r, Lavender.g, Lavender.b, .65f * (1 - progress)));
            }
        }

        float corePulse = (elapsed - 1.5f) / .4f;
        if (corePulse >= 0 && corePulse < 1)
            DrawShape(ring, pose.Center, Mathf.Lerp(68, 115, corePulse),
                new Color(Iris.r, Iris.g, Iris.b, .65f * (1 - corePulse)));
    }

    private void DrawBulletTrail(Bullet bullet)
    {
        if (bullet.Heavy)
        {
            DrawRailTrail(bullet);
            return;
        }

        float length = bullet.Velocity.magnitude * Mathf.Min(bullet.Age, .21f);
        if (length < 1)
            return;

        Vector2 tail = bullet.Position - bullet.Velocity.normalized * length;
        float width = bullet.Radius * 1.8f;
        DrawLine(tail, bullet.Position, width, new Color(Violet.r, Violet.g, Violet.b, .55f), trail);
        Vector2 core = Vector2.Lerp(tail, bullet.Position, .18f);
        DrawLine(core, bullet.Position, width * .46f, new Color(Lavender.r, Lavender.g, Lavender.b, .9f), trail);
    }

    private void DrawRailTrail(Bullet bullet)
    {
        Vector2 direction = bullet.Velocity.normalized;
        float speed = bullet.Velocity.magnitude;
        float maxLength = speed * RailTrailDuration;
        float headGap = bullet.Radius * .65f;
        float length = Mathf.Min(maxLength, Mathf.Max(0, speed * bullet.Age - headGap));
        if (length < 1)
            return;

        Vector2 near = bullet.Position - direction * headGap;
        for (float offset = 0; offset < length; offset += RailSegmentLength)
        {
            float segment = Mathf.Min(RailSegmentLength, length - offset);
            Vector2 front = near - direction * offset;
            Vector2 back = front - direction * segment;
            float strength = Mathf.Clamp01(1 - offset / maxLength);
            float width = bullet.Radius * Mathf.Lerp(1.2f, 2f, strength);
            float opacity = (.2f + .7f * strength) * Mathf.Clamp01(segment / RailSegmentLength);
            DrawLine(back, front, width, new Color(Violet.r, Violet.g, Violet.b, opacity), railSegment);
            DrawLine(back, front, width * .28f,
                new Color(Lavender.r, Lavender.g, Lavender.b, opacity * .75f), railSegment);
        }
    }

    private static float CannonCharge(float time)
    {
        for (int i = 0; i < CannonVolleyTimes.Count; i++)
        {
            float duration = i % CannonVolleyCount == 0 ? 1 : CannonInterval;
            float remaining = CannonVolleyTimes[i] - time;
            if (remaining > 0 && remaining <= duration)
                return 1 - remaining / duration;
        }
        return 0;
    }

    private static float CannonRecoil(float time)
    {
        for (int i = CannonVolleyTimes.Count - 1; i >= 0; i--)
        {
            float elapsed = time - CannonVolleyTimes[i];
            if (elapsed >= 0)
                return Mathf.Clamp01(1 - elapsed / CannonRecoilDuration);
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

        // Show the firing lanes once the rotating body has settled.
        float spin = CannonSpinOffset(time);
        if (spin > 0 && spin < 360)
            return;

        for (int i = 0; i < 3; i++)
        {
            float charge = CannonCharge(time);
            float deployment = CannonDeployment(time, i);
            if (charge <= 0 || deployment <= 0)
                continue;

            Vector2 direction = pose.Direction(CannonDirection(time, i)).normalized;
            Vector2 muzzle = pose.Point(CannonLocalPosition(time, i, deployment)
                + CannonDirection(time, i) * (24 * deployment));
            float distance = (560 - muzzle.y) / Mathf.Max(.1f, direction.y);
            DrawLine(muzzle, muzzle + direction * distance, HeavyRadius * 2,
                new Color(.73f, .28f, 1, .06f + .13f * charge));
            DrawLine(muzzle, muzzle + direction * distance, 2, new Color(.91f, .72f, 1, .8f));
        }
    }

    private void DrawCannon(float time, BossPose pose, int index, float reveal)
    {
        float charge = CannonCharge(time);
        float recoil = CannonRecoil(time);
        Vector2 direction = CannonDirection(time, index);
        Vector2 local = CannonLocalPosition(time, index, reveal);
        Vector2 center = pose.Point(local);
        Vector2 muzzle = pose.Point(local + direction * (24 * reveal));
        float rotation = pose.Angle + CannonAngle(time, index) - 90;
        float scale = pose.Scale * reveal;
        Color light = Color.Lerp(Lavender, Color.white, charge);

        DrawRectangle(center, 35 * scale, 48 * scale, Joint, rotation);
        DrawRectangle(center, 29 * scale, 42 * scale, Violet, rotation);
        DrawRectangle(center, 20 * scale, 34 * scale, Interior, rotation);
        DrawRectangle(muzzle, 40 * scale, 11 * scale, light, rotation);
        DrawRectangle(muzzle, 24 * scale, 5 * scale, Interior, rotation);
        if (charge > 0 || recoil > 0)
            DrawShape(disc, muzzle, (10 + 15 * Mathf.Max(charge, recoil)) * scale,
                new Color(.91f, .72f, 1, .55f + .35f * charge));
        if (recoil > 0)
        {
            DrawShape(ring, muzzle, (28 + 28 * (1 - recoil)) * scale,
                new Color(Iris.r, Iris.g, Iris.b, .8f * recoil));
            DrawShape(disc, muzzle, 17 * recoil * scale,
                new Color(1, 1, 1, .9f * recoil));
        }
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

    private static Texture2D CreateRailSegmentTexture()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Energy rail chevron",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float across = Mathf.Abs((y + .5f) / size * 2 - 1);
            float point = 1 - across;
            float rear = .02f + .18f * point;
            float front = .8f + .18f * point;
            for (int x = 0; x < size; x++)
            {
                float along = (x + .5f) / size;
                float edge = Mathf.Min(Mathf.Min(along - rear, front - along), (.96f - across) * .5f);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(edge * size + .5f) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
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
