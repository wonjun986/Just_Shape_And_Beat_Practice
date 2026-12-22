using System.Collections.Generic;
using UnityEngine;

// Procedural artwork and beat-synchronised attacks for the stage boss.
internal sealed class OrbitBreakBoss
{
    private static readonly Color Highlight = new Color(1f, .66f, .58f);
    private static readonly Color Crimson = new Color(1f, .08f, .12f);
    private static readonly Color Scarlet = new Color(1f, .32f, .27f);
    private static readonly Color Joint = new Color(.48f, .07f, .10f);
    private static readonly Color Interior = new Color(.18f, .025f, .04f);
    private static readonly Color Ember = new Color(1f, .16f, .06f);
    private static readonly float[] JointRadii = { 16f, 20f, 24f, 26f, 33f };
    private static readonly float[] RushStarts = { 2.5f, 18.5f };
    private static readonly float[] CannonStarts = { 8f, 24f };
    public const float IntroDuration = 4f;
    private const float HeadEntranceStart = .8f;
    private const float HeadEntranceDuration = .7f;
    private const float LeftArmEntrance = 1.65f;
    private const float RightArmEntrance = 2.65f;
    private const float IntroSettleStart = 3.45f;
    public const float DefeatDuration = 3f;
    public const float DefeatClearTime = 2.5f;
    public const float CoreBreakTime = 2f;
    public static readonly IReadOnlyList<float> DefeatImpactTimes = new float[] { 0, .5f, 1, 1.5f, CoreBreakTime };
    private const float RushDuration = 1.5f;
    private const float RushWarning = 1f;
    private const float RushRecovery = 1f;
    private const int RushBursts = 12;
    private const float WallImpactOffset = 1.25f;
    private const int CutterCount = 7;
    private const float CutterPitch = 80;
    private const float CutterHeight = 80.5f;
    private const float CutterRowDelay = .125f;
    private const float CutterRetreatDuration = .42f;
    public static IEnumerable<float> WallImpactTimes
    {
        get { foreach (float start in RushStarts) yield return start + WallImpactOffset; }
    }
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
    private const float CannonRecoveryTime = .65f;
    private const float CannonSpreadAngle = 45f;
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
    private readonly Texture2D faceSpike = CreateRadialTexture("Boss face spike", 3, 0);
    private readonly Texture2D gear = CreateRadialTexture("Boss articulated joint", 10, .48f, true);
    private readonly Texture2D armOrb = CreateRadialTexture("Boss spiked arm ball", 9, 0, true);
    private readonly Texture2D disc = CreateRadialTexture("Boss disc", 0, 0);
    private readonly Texture2D ring = CreateRadialTexture("Boss ring", 0, .72f);
    private readonly Texture2D diamond = CreateRadialTexture("Boss lens", 4, 0);
    private readonly Texture2D trail = CreateTrailTexture();
    private readonly Texture2D railSegment = CreateRailSegmentTexture();
    private readonly Texture2D cutterBlade = CreateCutterTexture();
    private float fireTime = -1;
    private float previousTime;
    private Vector2 volleyTarget;
    private readonly Vector2[] cannonStops = new Vector2[CannonStarts.Length * CannonDirectionCount];
    private readonly Vector2[] cannonRouteCorners = new Vector2[CannonStarts.Length * CannonDirectionCount];
    private readonly bool[] cannonRoutesPlanned = new bool[CannonStarts.Length * CannonDirectionCount];
    private readonly float[] cannonAimAngles = new float[CannonStarts.Length * CannonDirectionCount];

    public void Reset()
    {
        bullets.Clear();
        fireTime = -1;
        previousTime = 0;
        for (int i = 0; i < cannonStops.Length; i++)
        {
            cannonStops[i] = new Vector2(200, 135);
            cannonRouteCorners[i] = Vector2.zero;
            cannonRoutesPlanned[i] = false;
            cannonAimAngles[i] = 0;
        }
    }

    public void BeginDefeat()
    {
        bullets.Clear();
        fireTime = -1;
    }

    public void Dispose()
    {
        Object.Destroy(faceSpike);
        Object.Destroy(gear);
        Object.Destroy(armOrb);
        Object.Destroy(disc);
        Object.Destroy(ring);
        Object.Destroy(diamond);
        Object.Destroy(trail);
        Object.Destroy(railSegment);
        Object.Destroy(cutterBlade);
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

    private BossPose PoseAt(float time, bool preview = false)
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

        return new BossPose(preview ? HomeCenter(time) : CannonCenterAt(time));
    }

    private Vector2 CannonCenterAt(float time)
    {
        for (int attack = 0; attack < CannonStarts.Length; attack++)
        {
            float start = CannonStarts[attack];
            float retractEnd = CannonRetractAt(start) + CannonRetractTime;
            if (time < start - 1 || time >= retractEnd + CannonRecoveryTime) continue;
            int first = attack * CannonDirectionCount;
            if (time >= retractEnd)
                return Vector2.Lerp(cannonStops[first + CannonDirectionCount - 1], HomeCenter(time),
                    Mathf.SmoothStep(0, 1, (time - retractEnd) / CannonRecoveryTime));
            if (time < start)
                return FollowCannonRoute(HomeCenter(start - 1), cannonStops[first], cannonRouteCorners[first],
                    Mathf.SmoothStep(0, 1, (time - start + 1) / (1 - CannonAimLockTime)));

            int group = Mathf.Min((int)((time - start) / CannonGroupInterval), CannonDirectionCount - 1);
            Vector2 current = cannonStops[first + group];
            if (group == CannonDirectionCount - 1) return current;
            float turnStart = (CannonShotsPerDirection - 1) * CannonInterval + CannonTurnHold;
            float progress = (time - start - group * CannonGroupInterval - turnStart)
                / (CannonGroupInterval - CannonAimLockTime - turnStart);
            return FollowCannonRoute(current, cannonStops[first + group + 1], cannonRouteCorners[first + group + 1],
                Mathf.SmoothStep(0, 1, progress));
        }
        return HomeCenter(time);
    }

    private static Vector2 FollowCannonRoute(Vector2 from, Vector2 to, Vector2 corner, float progress)
    {
        float firstLength = Vector2.Distance(from, corner);
        float secondLength = Vector2.Distance(corner, to);
        float distance = (firstLength + secondLength) * Mathf.Clamp01(progress);
        if (distance <= firstLength && firstLength > .001f)
            return Vector2.Lerp(from, corner, distance / firstLength);
        return secondLength > .001f
            ? Vector2.Lerp(corner, to, (distance - firstLength) / secondLength) : to;
    }

    private static float DistanceToRoute(Vector2 player, Vector2 from, Vector2 corner, Vector2 to)
    {
        return Mathf.Min(DistanceToSegment(player, from, corner), DistanceToSegment(player, corner, to));
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float t = delta.sqrMagnitude > .001f ? Mathf.Clamp01(Vector2.Dot(point - from, delta) / delta.sqrMagnitude) : 0;
        return Vector2.Distance(point, from + delta * t);
    }

    private BossPose CannonBodyPoseAt(float time, bool preview = false)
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
        Vector2 local;
        switch (index)
        {
            case 0: local = new Vector2(side * 94, 25 + wave * 3); break;
            case 1: local = new Vector2(side * 137, 52 + wave * 5); break;
            case 2: local = new Vector2(side * 169, 97 + wave * 7); break;
            case 3: local = new Vector2(side * 182, 149 + wave * 8); break;
            default: local = new Vector2(side * 188, 214 + wave * 9); break;
        }
        foreach (float start in RushStarts)
        {
            float elapsed = time - start;
            const float poseTransition = .45f;
            if (elapsed < -poseTransition || elapsed >= RushDuration + poseTransition) continue;
            float spread = elapsed < 0
                ? Mathf.SmoothStep(0, 1, (elapsed + poseTransition) / poseTransition)
                : 1 - Mathf.SmoothStep(0, 1, (elapsed - RushDuration) / poseTransition);
            // Opposite diagonals, with a wave travelling out through the balls.
            // This arm motion is independent of the body's spinning angle.
            float flex = Mathf.Sin(time * 9 - index * .65f) * (6 + index * 2);
            Vector2 extended = new Vector2(side * (94 + index * 49),
                -side * (26 + index * 22 + flex));
            local = Vector2.Lerp(local, extended, spread);
            break;
        }
        return pose.Point(local);
    }

    private static Vector2 HandBead(BossPose pose, Vector2 hand, int index, float reveal = 1)
    {
        return hand + pose.Direction(new Vector2((index - 1) * 27, index == 1 ? 46 : 32)) * reveal;
    }

    public bool IsSpecialAttack(float time)
    {
        foreach (float start in RushStarts)
            if (time >= start - RushWarning && time < start + RushDuration + RushRecovery)
                return true;

        foreach (float start in CannonStarts)
            if (time >= start - 1 && time < CannonRetractAt(start) + CannonRetractTime + CannonRecoveryTime)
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

    public void Step(float time, float deltaTime, Vector2 player, OrbitBreakLaserEffects effects = null, BeatRushScreenShake shake = null)
    {
        // Track the player while travelling, then commit to the whole three-shot burst.
        for (int attack = 0; attack < CannonStarts.Length; attack++)
        {
            for (int group = 0; group < CannonDirectionCount; group++)
            {
                float fireAt = CannonStarts[attack] + group * CannonGroupInterval;
                float aimFrom = group == 0 ? fireAt - 1 : fireAt - CannonGroupInterval
                    + (CannonShotsPerDirection - 1) * CannonInterval + CannonTurnHold;
                int index = attack * CannonDirectionCount + group;
                if (time >= aimFrom && !cannonRoutesPlanned[index])
                {
                    // Pick the diagonally opposite corner from the player's current
                    // position at departure, and avoid cutting straight through them.
                    Vector2 destination = new Vector2(player.x < 500 ? 800 : 200, player.y < 280 ? 425 : 135);
                    Vector2 from = group == 0 ? HomeCenter(CannonStarts[attack] - 1) : cannonStops[index - 1];
                    Vector2 verticalFirst = new Vector2(from.x, destination.y);
                    Vector2 horizontalFirst = new Vector2(destination.x, from.y);
                    cannonStops[index] = destination;
                    cannonRouteCorners[index] = DistanceToRoute(player, from, verticalFirst, destination)
                        > DistanceToRoute(player, from, horizontalFirst, destination) ? verticalFirst : horizontalFirst;
                    cannonRoutesPlanned[index] = true;
                }
                if (time < aimFrom || previousTime >= fireAt - CannonAimLockTime) continue;
                cannonAimAngles[index] = TrackedCannonAngle(cannonStops[index], player);
            }
        }
        // Each burst is tied to a fixed musical time, even during a slow frame.
        foreach (float start in RushStarts)
        {
            if (previousTime < start && time >= start)
                shake?.Kick(start + IntroDuration, 5f, .18f);
            float impact = start + WallImpactOffset;
            if (previousTime < impact && time >= impact)
            {
                shake?.Kick(impact + IntroDuration, 18f, .38f);
                effects?.EmitRailFragments(new Vector2(995, RushY), Vector2.left, 48,
                    impact + IntroDuration, true);
            }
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
                Vector2 origin = ArmJoint(pose, fireTime, side, JointRadii.Length - 1);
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

    private static float TrackedCannonAngle(Vector2 stop, Vector2 player)
    {
        // Screen Y points down. Keep every ray of the fan aimed into the arena:
        // upper stops shoot down, lower stops shoot up, even if the player is behind.
        float forward = stop.y > 280 ? -90 : 90;
        Vector2 direction = player - stop;
        float target = direction.sqrMagnitude > 1
            ? Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg : forward;
        const float edgeMargin = 5;
        float trackingLimit = 90 - CannonSpreadAngle - edgeMargin;
        float turn = Mathf.Clamp(Mathf.DeltaAngle(forward, target), -trackingLimit, trackingLimit);
        return forward + turn - 90;
    }

    private float CannonAimOffset(float time)
    {
        for (int attack = 0; attack < CannonStarts.Length; attack++)
        {
            float start = CannonStarts[attack];
            float elapsed = time - start;
            if (elapsed < -1 || time >= CannonRetractAt(start) + CannonRetractTime)
                continue;
            int first = attack * CannonDirectionCount;
            if (elapsed < 0)
                return Mathf.LerpAngle(0, cannonAimAngles[first],
                    Mathf.SmoothStep(0, 1, (elapsed + 1) / (1 - CannonAimLockTime)));

            if (elapsed < CannonLastShotOffset)
            {
                int direction = Mathf.Min(Mathf.FloorToInt(elapsed / CannonGroupInterval), CannonDirectionCount - 1);
                float groupElapsed = elapsed - direction * CannonGroupInterval;
                float turnStart = (CannonShotsPerDirection - 1) * CannonInterval + CannonTurnHold;
                // Stay aimed in one direction for the full rhythmic three-shot group.
                if (direction == CannonDirectionCount - 1 || groupElapsed <= turnStart)
                    return cannonAimAngles[first + direction];

                float turn = (groupElapsed - turnStart) / (CannonGroupInterval - CannonAimLockTime - turnStart);
                return Mathf.LerpAngle(cannonAimAngles[first + direction], cannonAimAngles[first + direction + 1],
                    Mathf.SmoothStep(0, 1, turn));
            }

            float reset = (time - CannonRetractAt(start)) / CannonRetractTime;
            return Mathf.LerpAngle(cannonAimAngles[first + CannonDirectionCount - 1], 0,
                Mathf.SmoothStep(0, 1, reset));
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
        // The mounts form a rigid fan around the body, matching the firing lanes.
        return CannonDirection(time, index) * 83;
    }

    private static float CannonAngle(float time, int index)
    {
        // Barrels stay fixed relative to the body; BossPose supplies the rotation.
        return 90 + (1 - index) * CannonSpreadAngle;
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

    public bool TouchesPlayer(float time, Vector2 player)
    {
        if (time < 0)
            return false;

        BossPose pose = PoseAt(time);
        if (TouchesSquare(player, pose.Center, 64 * pose.Scale))
            return true;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < JointRadii.Length; i++)
            {
                if (TouchesSquare(player, ArmJoint(pose, time, side, i), JointRadii[i] * .95f * pose.Scale))
                    return true;
            }
            Vector2 hand = ArmJoint(pose, time, side, JointRadii.Length - 1);
            for (int i = 0; i < 3; i++)
                if (TouchesSquare(player, HandBead(pose, hand, i), 6 * pose.Scale))
                    return true;
        }

        pose = CannonBodyPoseAt(time);
        for (int i = 0; i < 3; i++)
        {
            float deployment = CannonDeployment(time, i);
            if (deployment > 0 && TouchesSquare(player,
                pose.Point(CannonLocalPosition(time, i, deployment)), 20 * pose.Scale * deployment))
                return true;
        }

        return false;
    }

    public bool HitsPlayer(float time, Vector2 player)
    {
        if (time < 0) return false;
        foreach (float impact in WallImpactTimes)
        {
            for (int row = 0; row < CutterCount; row++)
            {
                float length = CutterLength(time - impact, row);
                if (length <= 1) continue;
                // Match the horizontal blade body; the bevel is slightly narrower.
                if (Mathf.Abs(player.y - CutterY(row)) < CutterHeight * .5f + 9
                    && player.x + 9 >= 1000 - length + 8
                    && player.x - 9 <= 1000)
                    return true;
            }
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
        float start = (side < 0 ? LeftArmEntrance : RightArmEntrance) + index * .05f;
        return PopProgress(elapsed, start, .5f);
    }

    private static float ArmBreakTime(int side, int index)
    {
        return (side < 0 ? .5f : 1f) + (JointRadii.Length - 1 - index) * .055f;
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
        Vector2 resting = ArmJoint(pose, time, side, index);
        float reach = 94 + index * 49;
        // Raise the left chain towards ten o'clock, then the right towards two.
        Vector2 raised = pose.Point(new Vector2(side * .8660254f, -.5f) * reach);
        float settle = Mathf.SmoothStep(0, 1,
            (elapsed - IntroSettleStart) / (IntroDuration - IntroSettleStart));
        Vector2 target = Vector2.Lerp(raised, resting, settle);
        return Vector2.LerpUnclamped(pose.Center, target,
            ArmReveal(elapsed, side, index));
    }

    public void Draw(float time, bool preview, float introElapsed = IntroDuration, float defeatElapsed = -1)
    {
        Color previousColor = GUI.color;
        bool appearing = introElapsed < IntroDuration;
        bool defeating = defeatElapsed >= 0;
        BossPose pose = PoseAt(time, preview || appearing);
        if (appearing && !preview)
        {
            DrawIntroCaption(introElapsed);
            if (introElapsed < HeadEntranceStart)
            {
                GUI.color = previousColor;
                return;
            }
            float descent = Mathf.SmoothStep(0, 1,
                (introElapsed - HeadEntranceStart) / HeadEntranceDuration);
            float settle = Mathf.SmoothStep(0, 1,
                (introElapsed - IntroSettleStart) / (IntroDuration - IntroSettleStart));
            // Leave space above the head for the raised hands, then settle home.
            float entranceY = pose.Center.y + 80 * (1 - settle);
            pose = new BossPose(new Vector2(pose.Center.x, Mathf.Lerp(-120, entranceY, descent)),
                pose.Angle, pose.Scale);
        }
        Vector2 center = pose.Center;
        float scale = pose.Scale;
        float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Cos(time * 4 * Mathf.PI)), 8);

        if (!preview && !appearing && !defeating)
        {
            DrawAttackWarnings(time, CannonBodyPoseAt(time));
            DrawWallCutters(time);
        }

        // Curved chains of solid spiked balls, ending in large ring-shaped hands.
        for (int side = -1; side <= 1; side += 2)
        {
            // The arm grows out from the core, joint by joint, on its own beat.
            Vector2 previous = center;
            float previousRadius = 64 * scale;
            for (int i = 0; i < JointRadii.Length; i++)
            {
                float reveal = DefeatArmReveal(introElapsed, side, i, defeatElapsed);
                if (reveal <= 0)
                    break;
                Vector2 point = RevealedJoint(pose, time, side, i, introElapsed);
                float radius = JointRadii[i] * scale * reveal;
                Vector2 delta = point - previous;
                if (delta.magnitude > previousRadius + radius + 4 * scale)
                {
                    Vector2 connector = previous + delta.normalized
                        * ((delta.magnitude + previousRadius - radius) * .5f);
                    DrawShape(disc, connector, 3.5f * scale * Mathf.Min(reveal, 1), Crimson);
                }
                previous = point;
                previousRadius = radius;
            }

            for (int i = 0; i < JointRadii.Length; i++)
            {
                float reveal = DefeatArmReveal(introElapsed, side, i, defeatElapsed);
                if (reveal <= 0)
                    continue;
                Vector2 point = RevealedJoint(pose, time, side, i, introElapsed);
                float radius = JointRadii[i] * scale * reveal;
                if (i < JointRadii.Length - 1)
                {
                    DrawShape(armOrb, point, radius, Crimson, pose.Angle + side * time * 18);
                }
                else
                {
                    DrawShape(disc, point, radius * .9f, Interior);
                    DrawShape(gear, point, radius, Crimson, pose.Angle + side * time * 25);
                    DrawShape(disc, point, radius * .23f, Crimson);
                }
            }

            float handReveal = DefeatArmReveal(introElapsed, side, JointRadii.Length - 1, defeatElapsed);
            Vector2 hand = RevealedJoint(pose, time, side, JointRadii.Length - 1, introElapsed);
            if (handReveal > 0)
            {
                for (int bead = 0; bead < 3; bead++)
                    DrawShape(disc, HandBead(pose, hand, bead, handReveal),
                        6 * scale * handReveal, Crimson);
            }

            if (!preview && !appearing && !defeating && fireTime >= 0)
            {
                float charge = Mathf.Clamp01(1 - (fireTime - time) * 2);
                DrawShape(ring, hand, 38 + charge * 8, new Color(1, .32f, .27f, .9f));
                DrawLine(hand, volleyTarget, 2, new Color(1, .16f, .12f, .2f + charge * .3f));
            }
        }

        // Arms use the base pose above; the body and cannons share this turn.
        if (!appearing) pose = CannonBodyPoseAt(time, preview);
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
            // Circular face with a spiked crown and a barred grin.
            float coreScale = scale;
            Color shellColor = Crimson;
            if (defeating)
            {
                float destabilise = Mathf.Clamp01(defeatElapsed / CoreBreakTime);
                float flash = Mathf.Pow(Mathf.Max(0, Mathf.Sin(defeatElapsed * 20)), 6) * destabilise;
                coreScale *= 1 + .09f * flash;
                shellColor = Color.Lerp(Crimson, Highlight, flash * .8f);
            }
            DrawSmilingFace(new BossPose(center, pose.Angle, coreScale), pulse, shellColor);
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
                DrawShape(disc, bullet.Position, bullet.Radius + 7, new Color(Crimson.r, Crimson.g, Crimson.b, .22f));
                DrawShape(disc, bullet.Position, bullet.Radius, Crimson);
                DrawShape(ring, bullet.Position, bullet.Radius * .88f, Scarlet);
                Vector2 direction = bullet.Velocity.normalized;
                DrawLine(bullet.Position - direction * 28, bullet.Position + direction * 28,
                    bullet.Radius * 1.65f, Highlight, railSegment);
            }
            else
            {
                DrawShape(diamond, bullet.Position, bullet.Radius + 2, Crimson, 45);
                DrawShape(disc, bullet.Position, bullet.Radius * .5f, Scarlet);
            }
        }
        GUI.color = previousColor;
    }

    private void DrawSmilingFace(BossPose pose, float pulse, Color faceColor)
    {
        for (int i = 0; i < 5; i++)
        {
            float angle = -157 + i * 32;
            float radians = angle * Mathf.Deg2Rad;
            Vector2 point = pose.Point(new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * 76);
            float radius = i % 2 == 0 ? 13 : 9;
            DrawShape(faceSpike, point, radius * pose.Scale, faceColor, pose.Angle + angle);
        }

        // Two filled circles leave a clean, thick outline around the dark face.
        DrawShape(disc, pose.Center, 64 * pose.Scale, faceColor);
        DrawShape(disc, pose.Center, 55 * pose.Scale, Interior);

        Vector2 leftEye = pose.Point(new Vector2(-21, -14));
        Vector2 rightEye = pose.Point(new Vector2(25, -14));
        DrawShape(disc, leftEye, (19 + pulse * .5f) * pose.Scale, faceColor);
        DrawShape(disc, leftEye, 13 * pose.Scale, Highlight);
        DrawShape(disc, rightEye, 12 * pose.Scale, faceColor);
        DrawShape(disc, rightEye, 7 * pose.Scale, Highlight);

        // Closely spaced vertical bars form the reference's broad, curved grin.
        for (int i = -6; i <= 6; i++)
        {
            float x = i * 6;
            float bottom = 19 + 23 * Mathf.Sqrt(Mathf.Max(0, 1 - x * x / (38 * 38)));
            const float top = 14;
            Vector2 point = pose.Point(new Vector2(x, (top + bottom) * .5f));
            DrawRectangle(point, 3.5f * pose.Scale, (bottom - top) * pose.Scale, faceColor, pose.Angle);
        }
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
        DrawShape(ring, center, shockwave, new Color(Ember.r, Ember.g, Ember.b, .77f * fade * fade));
        DrawShape(ring, center, shockwave * .78f, new Color(Crimson.r, Crimson.g, Crimson.b, .65f * fade));
        float flash = Mathf.Clamp01(1 - age / (core ? .18f : .11f));
        DrawShape(disc, center, radius * (1 + spread), new Color(Highlight.r, Highlight.g, Highlight.b, .82f * flash));

        int count = core ? 42 : 9;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 137.508f + seed * 19) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float velocity = (core ? 230 : 95) + (i * 73 + seed * 13) % (core ? 310 : 135);
            float travel = radius * .2f + velocity * (1 - Mathf.Exp(-2.8f * age)) / 2.8f;
            Vector2 point = center + direction * travel;
            float size = (core ? 7 : 4) + (i * 17 + seed) % (core ? 11 : 7);
            Color color = i % 5 == 0 ? Highlight : i % 3 == 0 ? Ember : i % 2 == 0 ? Scarlet : Crimson;
            color.a = fade * fade;
            DrawShape(i % 3 == 0 ? disc : diamond, point, size * fade, color,
                seed * 17 + i * 29 + age * (i % 2 == 0 ? 260 : -260));
        }
    }

    private static float CutterY(int row) => (row + .5f) * CutterPitch;

    private static float CutterLength(float elapsed, int row)
    {
        if (elapsed < 0) return 0;
        float retreat = .25f + row * CutterRowDelay;
        float extension = PopProgress(elapsed, 0, .13f)
            * (1 - Mathf.SmoothStep(0, 1, (elapsed - retreat) / CutterRetreatDuration));
        return (360 + 65 * Mathf.Sin(row * .85f)) * Mathf.Max(0, extension);
    }

    private void DrawWallCutters(float time)
    {
        foreach (float impact in WallImpactTimes)
        {
            float elapsed = time - impact;
            if (elapsed < -.45f || elapsed > .25f + (CutterCount - 1) * CutterRowDelay + CutterRetreatDuration)
                continue;
            if (elapsed < 0)
            {
                float charge = Mathf.Clamp01(1 + elapsed / .45f);
                for (int row = 0; row < CutterCount; row++)
                {
                    float reach = 360 + 65 * Mathf.Sin(row * .85f);
                    DrawRectangle(new Vector2(1000 - reach * .5f, CutterY(row)), reach, CutterHeight,
                        new Color(Crimson.r, Crimson.g, Crimson.b, .06f + .12f * charge));
                    DrawRectangle(new Vector2(1000 - reach * .5f, CutterY(row)), reach, 2,
                        new Color(Scarlet.r, Scarlet.g, Scarlet.b, .4f + .4f * charge));
                }
            }
            else
            {
                for (int row = 0; row < CutterCount; row++)
                {
                    float length = CutterLength(elapsed, row);
                    if (length <= 1) continue;
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(1000 - length, CutterY(row) - CutterHeight * .5f,
                        length + 12, CutterHeight), cutterBlade);
                }
            }
            float flash = elapsed < 0 ? 0 : Mathf.Clamp01(1 - elapsed / .3f);
            DrawRectangle(new Vector2(996, 280), 8 + flash * 18, 560,
                new Color(Crimson.r, Crimson.g, Crimson.b, .25f + .7f * flash));
        }
    }

    private static Texture2D CreateCutterTexture()
    {
        const int width = 512, height = 64;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // Slanted knife tip, bevelled edges and diagonal snap-off grooves.
                float tip = (height - 1 - y) * .55f;
                if (x < tip) continue;
                bool groove = Mathf.Repeat(x + y * .55f, 64) < 4;
                Color color = groove ? Interior : y < 5 || y > height - 6 ? Scarlet : Crimson;
                if (!groove && y >= 5 && y <= 8) color = Highlight;
                pixels[y * width + x] = color;
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Wall snap-off cutter blade",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static string IntroGlyph(char letter)
    {
        switch (letter)
        {
            case 'F': return "11111" + "10000" + "10000" + "11110" + "10000" + "10000" + "10000";
            case 'I': return "11111" + "00100" + "00100" + "00100" + "00100" + "00100" + "11111";
            case 'N': return "10001" + "11001" + "11001" + "10101" + "10011" + "10011" + "10001";
            case 'A': return "01110" + "11011" + "10001" + "10001" + "11111" + "10001" + "10001";
            case 'L': return "10000" + "10000" + "10000" + "10000" + "10000" + "10000" + "11111";
            case 'B': return "11110" + "10001" + "10001" + "11110" + "10001" + "10001" + "11110";
            case 'O': return "01110" + "10001" + "10001" + "10001" + "10001" + "10001" + "01110";
            case 'S': return "01111" + "10000" + "10000" + "01110" + "00001" + "00001" + "11110";
            default: return null;
        }
    }

    private static void DrawIntroCaption(float elapsed)
    {
        const string caption = "FINAL BOSS";
        const float cell = 4;
        float width = (caption.Length * 6 - 1) * cell;
        float alpha = Mathf.Clamp01(elapsed / .12f)
            * Mathf.Clamp01((IntroDuration - elapsed) / .35f);
        float x = 1000 - 32 - width;
        const float y = 478;
        Color color = new Color(Crimson.r, Crimson.g, Crimson.b, alpha);
        for (int letter = 0; letter < caption.Length; letter++)
        {
            string glyph = IntroGlyph(caption[letter]);
            if (glyph == null) continue;
            for (int row = 0; row < 7; row++)
                for (int column = 0; column < 5; column++)
                    if (glyph[row * 5 + column] == '1')
                        DrawRectangle(new Vector2(x + (letter * 6 + column + .5f) * cell,
                            y + (row + .5f) * cell), cell, cell, color);
        }
        DrawRectangle(new Vector2(x + width * .5f, y + 7 * cell + 10), width, 2, color);
    }

    private void DrawIntroPulses(BossPose pose, float elapsed)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float start = side < 0 ? LeftArmEntrance : RightArmEntrance;
            float progress = (elapsed - start) / .35f;
            if (progress >= 0 && progress < 1)
            {
                Vector2 point = pose.Point(new Vector2(side * 68, -8));
                DrawShape(ring, point, Mathf.Lerp(14, 92, progress),
                    new Color(Scarlet.r, Scarlet.g, Scarlet.b, .65f * (1 - progress)));
            }
        }

        float corePulse = (elapsed - HeadEntranceStart - HeadEntranceDuration) / .4f;
        if (corePulse >= 0 && corePulse < 1)
            DrawShape(ring, pose.Center, Mathf.Lerp(68, 115, corePulse),
                new Color(Ember.r, Ember.g, Ember.b, .65f * (1 - corePulse)));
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
        DrawLine(tail, bullet.Position, width, new Color(Crimson.r, Crimson.g, Crimson.b, .55f), trail);
        Vector2 core = Vector2.Lerp(tail, bullet.Position, .18f);
        DrawLine(core, bullet.Position, width * .46f, new Color(Scarlet.r, Scarlet.g, Scarlet.b, .9f), trail);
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
            DrawLine(back, front, width, new Color(Crimson.r, Crimson.g, Crimson.b, opacity), railSegment);
            DrawLine(back, front, width * .28f,
                new Color(Scarlet.r, Scarlet.g, Scarlet.b, opacity * .75f), railSegment);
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
            DrawRectangle(new Vector2(500, RushY), 1000, 74, new Color(Crimson.r, Crimson.g, Crimson.b, .12f + .12f * charge));
            DrawRectangle(new Vector2(500, RushY - 37), 1000, 2, Crimson);
            DrawRectangle(new Vector2(500, RushY + 37), 1000, 2, Crimson);
            for (float x = 36; x < 1000; x += 90)
            {
                DrawLine(new Vector2(x, RushY - 13), new Vector2(x + 15, RushY), 3, Scarlet);
                DrawLine(new Vector2(x + 15, RushY), new Vector2(x, RushY + 13), 3, Scarlet);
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
            // The arena GUI clips the ray, including upward and sideways shots.
            const float distance = 1600;
            DrawLine(muzzle, muzzle + direction * distance, HeavyRadius * 2,
                new Color(Crimson.r, Crimson.g, Crimson.b, .06f + .13f * charge));
            DrawLine(muzzle, muzzle + direction * distance, 2, new Color(Scarlet.r, Scarlet.g, Scarlet.b, .8f));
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
        Color light = Color.Lerp(Scarlet, Highlight, charge);

        DrawRectangle(center, 35 * scale, 48 * scale, Joint, rotation);
        DrawRectangle(center, 29 * scale, 42 * scale, Crimson, rotation);
        DrawRectangle(center, 20 * scale, 34 * scale, Interior, rotation);
        DrawRectangle(muzzle, 40 * scale, 11 * scale, light, rotation);
        DrawRectangle(muzzle, 24 * scale, 5 * scale, Interior, rotation);
        if (charge > 0 || recoil > 0)
            DrawShape(disc, muzzle, (10 + 15 * Mathf.Max(charge, recoil)) * scale,
                new Color(Scarlet.r, Scarlet.g, Scarlet.b, .55f + .35f * charge));
        if (recoil > 0)
        {
            DrawShape(ring, muzzle, (28 + 28 * (1 - recoil)) * scale,
                new Color(Ember.r, Ember.g, Ember.b, .8f * recoil));
            DrawShape(disc, muzzle, 17 * recoil * scale,
                new Color(Highlight.r, Highlight.g, Highlight.b, .9f * recoil));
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
        float length = delta.magnitude;
        if (length < .001f || width <= 0) return;
        Vector2 direction = delta / length;
        Matrix4x4 previous = GUI.matrix;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(0, 0, angle);
        Texture2D source = texture != null ? texture : Texture2D.whiteTexture;
        GUI.color = color;

        // IMGUI clips the unrotated destination rectangle inside BeginGroup.
        // A long upward/leftward ray can therefore lose its visible end even
        // though its rotated geometry is inside the arena. Keep each rectangle
        // small and centred on its own piece of the path instead.
        const float sectionLength = 12;
        for (float offset = 0; offset < length; offset += sectionLength)
        {
            float section = Mathf.Min(sectionLength, length - offset);
            Vector2 center = start + direction * (offset + section * .5f);
            float margin = width * .5f + section;
            if (center.x < -margin || center.x > 1000 + margin ||
                center.y < -margin || center.y > 560 + margin)
                continue;

            GUI.matrix = previous * Matrix4x4.TRS(center, rotation, Vector3.one)
                * Matrix4x4.Translate(-center);
            // Preserve the original texture coordinates across section joins.
            GUI.DrawTextureWithTexCoords(
                new Rect(center.x - section * .5f, center.y - width * .5f, section, width),
                source, new Rect(offset / length, 0, section / length, 1));
        }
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
