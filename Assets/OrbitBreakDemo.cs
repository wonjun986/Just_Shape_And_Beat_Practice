using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class OrbitBreakDemo : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Launch()
    {
        if (!Object.FindAnyObjectByType<OrbitBreakDemo>())
            new GameObject("Beat Rush").AddComponent<OrbitBreakDemo>();
    }
    struct Beam { public Vector2 point; public float angle, fire; public bool fired; }
    struct DashEcho
    {
        public Vector2 position;
        public float born;
        public int health;
    }
    struct PlayerFragment
    {
        public Vector2 position, velocity;
        public float born, spin;
    }
    readonly List<Beam> beams = new List<Beam>();
    readonly List<DashEcho> dashEchoes = new List<DashEcho>();
    readonly List<PlayerFragment> playerFragments = new List<PlayerFragment>();
    const int MaxHealth = 6;
    const float FragmentLifetime = .7f;
    // Remove the corners first, keeping the surviving pieces connected.
    static readonly int[] PlayerPieceOrder = { 0, 2, 5, 3, 1, 4 };
    float fragmentTime;
    readonly Texture2D[] playerShapes = new Texture2D[MaxHealth + 1];
    Vector2 playerSquash = Vector2.one;
    Vector2 squashVelocity;
    const float EchoLifetime = .28f;
    const float EchoInterval = .018f;
    const int SampleRate = 24000;
    const int CombatDuration = 32;
    const float StageDuration = CombatDuration + OrbitBreakBoss.IntroDuration;
    const float PlaybackDuration = StageDuration + OrbitBreakBoss.DefeatDuration;
    Vector2 pos;
    float time, dash, shield;
    float lastEchoTime;
    int hp, beat;
    AudioSource music;
    AudioClip stageClip, titleClip;
    BeatRushTitle title;
    BeatRushApproach approach;
    double titleStartDsp;
    float titleStartRealtime;
    float arrivalStart = -1;
    bool victoryStarted;
    float victoryElapsed;
    OrbitBreakBoss boss;
    OrbitBreakLaserEffects laserEffects;
    BeatRushScreenShake screenShake;
    bool paused, ready, approaching;
    static readonly Color Mint = new Color(.55f,1,.8f);
    static readonly float[] BeamAngles = { 0, 90, 37, -37 };

    void Awake()
    {
        CreatePlayerShapes();
        boss = new OrbitBreakBoss();
        title = new BeatRushTitle();
        approach = new BeatRushApproach();
        laserEffects = new OrbitBreakLaserEffects();
        screenShake = new BeatRushScreenShake();
        foreach(float angle in BeamAngles)
        {
            laserEffects.Prepare(angle);
            laserEffects.Prepare(angle + 90);
        }
        music = gameObject.AddComponent<AudioSource>();
        const int rate = SampleRate;
        int introSamples = (int)(rate * OrbitBreakBoss.IntroDuration);
        float[] data = new float[rate * (int)PlaybackDuration];
        FillIntroMusic(data, rate);
        float[] roots = {55,41.203f,65.406f,49};
        int[] notes = {12,19,24,27,31,24,19,24};
        for(int i=0;i<256;i++)
        {
            float root = roots[i/16%4];
            float f = root*Mathf.Pow(2,notes[i%8]/12f);
            for(int j=0;j<3000;j++)
            {
                float x = (float)j/rate;
                float s = .14f*Mathf.Sin(6.283185f*f*x)*Mathf.Exp(-36*x);
                if(i%4==0) s += .5f*Mathf.Sin(6.283185f*(120-380*x)*x)*Mathf.Exp(-30*x);
                if(i%4==2) s += .23f*Mathf.Sin(6.283185f*root*x)*Mathf.Exp(-28*x);
                data[introSamples+i*3000+j] = s*Mathf.Clamp01((2999-j)/100f);
            }
        }
        MixCannonSounds(data, rate, introSamples);
        MixWallImpacts(data, rate, introSamples);
        MixDefeatMusic(data, rate, (int)(rate * StageDuration));
        stageClip = AudioClip.Create("Solar Tide",data.Length,1,rate,false);
        stageClip.SetData(data,0);
        float[] titleSamples = BeatRushTitle.CreateMusic(rate);
        titleClip = AudioClip.Create("Beat Rush - Title", titleSamples.Length, 1, rate, false);
        titleClip.SetData(titleSamples,0);
        ResetRound();
        ready = true;
        music.clip = titleClip;
        music.loop = true;
        titleStartDsp = AudioSettings.dspTime + .05;
        titleStartRealtime = Time.unscaledTime + .05f;
        music.PlayScheduled(titleStartDsp);
    }
    static void FillIntroMusic(float[] data, int rate)
    {
        const float beatDuration = .5f;
        float[] notes = { 110, 165, 220, 330, 165, 220, 330, 440 };
        int samplesPerBeat = (int)(rate * beatDuration);
        for(int beatIndex=0; beatIndex<notes.Length; beatIndex++)
        {
            for(int j=0; j<samplesPerBeat; j++)
            {
                float t = (float)j / rate;
                float envelope = Mathf.Clamp01(j / 80f) * Mathf.Exp(-12 * t)
                    * Mathf.Clamp01((samplesPerBeat - 1 - j) / 100f);
                float bass = .22f * Mathf.Sin(2 * Mathf.PI * notes[beatIndex] * t);
                float accent = .12f * Mathf.Sin(2 * Mathf.PI * notes[beatIndex] * 2 * t);
                float impact = .3f * Mathf.Sin(2 * Mathf.PI * (140 - 180 * t) * t) * Mathf.Exp(-28 * t);
                data[beatIndex * samplesPerBeat + j] = (bass + accent + impact) * envelope;
            }
        }
    }
    static void MixCannonSounds(float[] data, int rate, int introSamples)
    {
        int duration = (int)(rate * .26f);
        foreach(float fireTime in OrbitBreakBoss.CannonVolleyTimes)
        {
            int start = introSamples + Mathf.RoundToInt(fireTime * rate);
            uint noiseState = 0x7134ac2d;
            for(int j=0; j<duration && start+j<data.Length; j++)
            {
                float t = (float)j / rate;
                noiseState = unchecked(noiseState * 1664525u + 1013904223u);
                float noise = (noiseState >> 8) / 8388608f - 1f;
                float bass = .55f * Mathf.Sin(2 * Mathf.PI * (92 * t - 105 * t * t)) * Mathf.Exp(-16 * t);
                float crack = .18f * noise * Mathf.Exp(-45 * t);
                float attack = Mathf.Clamp01(j / 24f) * Mathf.Clamp01((duration - 1 - j) / 100f);
                data[start+j] = Mathf.Clamp(data[start+j] + (bass + crack) * attack, -.98f, .98f);
            }
        }
    }
    static void MixWallImpacts(float[] data, int rate, int introSamples)
    {
        foreach(float impact in OrbitBreakBoss.WallImpactTimes)
        {
            int start = introSamples + Mathf.RoundToInt(impact * rate);
            int duration = Mathf.RoundToInt(.38f * rate);
            uint noiseState = 0x9b41c3u;
            for(int j = 0; j < duration && start + j < data.Length; j++)
            {
                float t = j / (float)rate;
                noiseState = unchecked(noiseState * 1664525u + 1013904223u);
                float noise = (noiseState >> 8) / 8388608f - 1;
                float thud = .64f * Mathf.Sin(2 * Mathf.PI * (75 * t - 60 * t * t)) * Mathf.Exp(-13 * t);
                float crack = .28f * noise * Mathf.Exp(-36 * t);
                float envelope = Mathf.Clamp01(j / 24f) * Mathf.Clamp01((duration - 1 - j) / 100f);
                data[start + j] = Mathf.Clamp(data[start + j] + (thud + crack) * envelope, -.98f, .98f);
            }
        }
    }

    static void MixDefeatMusic(float[] data, int rate, int offset)
    {
        foreach(float hit in OrbitBreakBoss.DefeatImpactTimes)
        {
            bool core = hit == OrbitBreakBoss.CoreBreakTime;
            int start = offset + Mathf.RoundToInt(hit * rate);
            int duration = (int)(rate * (core ? .47f : .28f));
            uint noiseState = unchecked(0x52a91d3fu + (uint)start);
            for(int j=0; j<duration && start+j<data.Length; j++)
            {
                float t = (float)j / rate;
                noiseState = unchecked(noiseState * 1664525u + 1013904223u);
                float noise = (noiseState >> 8) / 8388608f - 1;
                float bass = (core ? .64f : .36f) * Mathf.Sin(2 * Mathf.PI * (90 * t - 85 * t * t))
                    * Mathf.Exp(-(core ? 10 : 20) * t);
                float crack = (core ? .26f : .15f) * noise * Mathf.Exp(-23 * t);
                float envelope = Mathf.Clamp01(j / 35f) * Mathf.Clamp01((duration - 1 - j) / 100f);
                data[start+j] = Mathf.Clamp(data[start+j] + (bass + crack) * envelope, -.98f, .98f);
            }
        }

        int clearStart = offset + Mathf.RoundToInt(OrbitBreakBoss.DefeatClearTime * rate);
        for(int j=0; clearStart+j<data.Length; j++)
        {
            float t = (float)j / rate;
            float chord = .14f * (Mathf.Sin(2 * Mathf.PI * 220 * t) + Mathf.Sin(2 * Mathf.PI * 277.18f * t)
                + Mathf.Sin(2 * Mathf.PI * 329.63f * t) + Mathf.Sin(2 * Mathf.PI * 440 * t));
            float envelope = Mathf.Clamp01(j / 100f) * Mathf.Exp(-3.5f * t)
                * Mathf.Clamp01((data.Length - 1 - clearStart - j) / 300f);
            data[clearStart+j] = Mathf.Clamp(data[clearStart+j] + chord * envelope, -.98f, .98f);
        }
    }
    void OnDestroy()
    {
        foreach(Texture2D shape in playerShapes)
            if(shape) Destroy(shape);
        if(music) music.Stop();
        if(stageClip) Destroy(stageClip);
        if(titleClip) Destroy(titleClip);
        title?.Dispose();
        boss?.Dispose();
        laserEffects?.Dispose();
    }
    void ResetRound()
    {
        playerSquash = Vector2.one;
        squashVelocity = Vector2.zero;
        beams.Clear();
        laserEffects.Reset();
        screenShake.Reset();
        dashEchoes.Clear();
        playerFragments.Clear();
        fragmentTime = 0;
        lastEchoTime = float.NegativeInfinity;
        boss.Reset();
        pos = new Vector2(500,280);
        time = shield = beat = 0;
        victoryStarted = false;
        victoryElapsed = 0;
        dash = -1;
        hp = MaxHealth;
        paused = false;
    }
    void Restart()
    {
        ResetRound();
        ready = false;
        approaching = false;
        arrivalStart = -1;
        pos = BeatRushApproach.ArenaEntrance;
        music.Stop();
        music.loop = false;
        music.volume = 1;
        music.clip = stageClip;
        music.Play();
    }
    void StartApproach()
    {
        ResetRound();
        ready = false;
        approaching = true;
        arrivalStart = -1;
        pos = BeatRushApproach.StartPosition;
        // Keep the title rhythm underneath the short approach, then transition
        // to the boss's music as the player enters the arena.
        music.volume = .65f;
    }
    float TitleElapsed()
    {
        float elapsed = music.isPlaying
            ? (float)(AudioSettings.dspTime - titleStartDsp)
            : Time.unscaledTime - titleStartRealtime;
        return Mathf.Max(0, elapsed);
    }
    void Update()
    {
        if(boss == null || laserEffects == null || screenShake == null || title == null || approach == null) return;
        // Continue the final shatter after combat and music stop; freeze on pause.
        if(!paused)
        {
            fragmentTime += Time.unscaledDeltaTime;
            for(int i = playerFragments.Count - 1; i >= 0; i--)
                if(fragmentTime - playerFragments[i].born >= FragmentLifetime)
                    playerFragments.RemoveAt(i);
        }
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if(k==null) return;
        bool retry=k.enterKey.wasPressedThisFrame, pause=k.pKey.wasPressedThisFrame;
        bool boost=k.spaceKey.wasPressedThisFrame, mute=k.mKey.wasPressedThisFrame;
        Vector2 move = new Vector2((k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0),
            (k.sKey.isPressed||k.downArrowKey.isPressed?1:0)-(k.wKey.isPressed||k.upArrowKey.isPressed?1:0));
#else
        bool retry=Input.GetKeyDown(KeyCode.Return), pause=Input.GetKeyDown(KeyCode.P);
        bool boost=Input.GetKeyDown(KeyCode.Space), mute=Input.GetKeyDown(KeyCode.M);
        Vector2 move = new Vector2(
            (Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0),
            (Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0)-(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0));
#endif
        if(!Application.isFocused)
        {
            move = Vector2.zero;
            boost = retry = pause = mute = false;
        }
        if(mute) music.mute = !music.mute;
        if(ready){ if(retry) StartApproach(); return; }
        if(!approaching && hp==0){ if(retry) Restart(); return; }
        if(victoryStarted && victoryElapsed>=OrbitBreakBoss.DefeatClearTime && retry)
        {
            Restart();
            return;
        }
        if(pause)
        {
            paused = !paused;
            if(paused) music.Pause(); else music.UnPause();
        }
        if(paused) return;
        if(victoryStarted)
        {
            float victoryTarget = music.isPlaying ? music.timeSamples/(float)SampleRate : PlaybackDuration;
            AdvanceVictory(victoryTarget - StageDuration);
            return;
        }
        Vector2 direction = move.normalized;
        if(boost && direction != Vector2.zero && time-dash>=.72f) dash=time;
        if(approaching)
        {
            UpdateApproach(direction, Mathf.Min(Time.unscaledDeltaTime, .1f));
            return;
        }
        float playbackTarget = music.isPlaying ? music.timeSamples/(float)SampleRate : PlaybackDuration;
        float target = Mathf.Min(playbackTarget, StageDuration);
        while(time<target && hp>0)
        {
            float dt=Mathf.Min(.01f,target-time);
            time+=dt;
            bool fast=time-dash<.15f;
            MovePlayer(direction, fast, dt, 12, 988, 12, 548);

            // The intro is safe, but the player can still move and dash.
            float combatTime = time - OrbitBreakBoss.IntroDuration;
            if(combatTime < 0) continue;

            if((int)(combatTime*2)>beat)
            {
                beat++;
                boss.ScheduleVolley(beat, pos);
                if(beat>=2 && beat<=62 && (beat%2==0 || beat>=48)
                    && !boss.IsSpecialAttack(beat*.5f) && !boss.IsSpecialAttack((beat+1)*.5f))
                {
                    int n=beat/2%(beat<16?2:4);
                    float angle=BeamAngles[n];
                    float fire = OrbitBreakBoss.IntroDuration + (beat+1)*.5f;
                    QueueBeam(pos, angle, fire);
                    if(beat>=32 && beat%4==0)
                        QueueBeam(pos, angle + 90, fire);
                }
            }
            boss.Step(combatTime, dt, pos, laserEffects, screenShake);
            if(time>=shield && (boss.TouchesPlayer(combatTime, pos)
                || (!fast && boss.HitsPlayer(combatTime, pos))))
                TakeDamage();
            for(int i=beams.Count-1;i>=0;i--)
            {
                Beam b=beams[i];
                if(time>=b.fire && !b.fired)
                {
                    laserEffects.EmitFragments(b.point, b.angle, b.fire);
                    screenShake.Kick(b.fire, 7f, .19f);
                    b.fired = true;
                    beams[i] = b;
                }
                if(time>b.fire+.21f){ beams.RemoveAt(i); continue; }
                if(time<b.fire || fast || time<shield) continue;
                float a=b.angle*Mathf.Deg2Rad;
                if(Mathf.Abs(Vector2.Dot(pos-b.point,new Vector2(-Mathf.Sin(a),Mathf.Cos(a))))<39)
                    TakeDamage();
            }
            laserEffects.Step(time);
        }
        if(time>=StageDuration && hp>0)
        {
            BeginVictory();
            AdvanceVictory(playbackTarget - StageDuration);
        }
    }
    void BeginVictory()
    {
        victoryStarted = true;
        victoryElapsed = 0;
        beams.Clear();
        dashEchoes.Clear();
        boss.BeginDefeat();
        laserEffects.Reset();
        screenShake.Reset();
        screenShake.Kick(StageDuration, 7f, .2f);
    }
    void AdvanceVictory(float elapsed)
    {
        float previous = victoryElapsed;
        victoryElapsed = Mathf.Clamp(elapsed, previous, OrbitBreakBoss.DefeatDuration);
        foreach(float hit in OrbitBreakBoss.DefeatImpactTimes)
        {
            if(previous < hit && victoryElapsed >= hit)
            {
                bool core = hit == OrbitBreakBoss.CoreBreakTime;
                screenShake.Kick(StageDuration + hit, core ? 19f : 9f, core ? .38f : .21f);
            }
        }
    }
    void UpdateApproach(Vector2 direction, float deltaTime)
    {
        float target = time + deltaTime;
        while(time < target)
        {
            float dt = Mathf.Min(.01f, target - time);
            time += dt;
            if(arrivalStart >= 0)
            {
                UpdateDashEchoes(pos, false);
                if(time - arrivalStart >= BeatRushApproach.ArrivalDuration)
                {
                    Restart();
                    return;
                }
                continue;
            }

            bool fast = time - dash < .15f;
            MovePlayer(direction, fast, dt, BeatRushApproach.Left + 12, BeatRushApproach.Right - 12,
                BeatRushApproach.ExitY, BeatRushApproach.RouteHeight - 12);
            if(BeatRushApproach.HasReachedGate(pos))
                arrivalStart = time;
        }
    }

    void MovePlayer(Vector2 direction, bool fast, float dt, float left, float right, float top, float bottom)
    {
        Vector2 previousPos = pos;
        pos += direction * (fast ? 1050 : 295) * dt;
        pos.x = Mathf.Clamp(pos.x, left, right);
        pos.y = Mathf.Clamp(pos.y, top, bottom);
        Vector2 movement = (pos - previousPos).sqrMagnitude > .001f ? direction : Vector2.zero;
        float stretch = fast ? .28f : .10f;
        Vector2 targetShape = new Vector2(
            1 + (Mathf.Abs(movement.x) - Mathf.Abs(movement.y)) * stretch,
            1 + (Mathf.Abs(movement.y) - Mathf.Abs(movement.x)) * stretch);
        playerSquash = Vector2.SmoothDamp(playerSquash, targetShape, ref squashVelocity, .09f,
            Mathf.Infinity, dt);
        UpdateDashEchoes(previousPos, fast);
    }
    void QueueBeam(Vector2 point, float angle, float fire)
    {
        laserEffects.Prepare(angle);
        beams.Add(new Beam { point = point, angle = angle, fire = fire });
    }
    void UpdateDashEchoes(Vector2 previousPos, bool fast)
    {
        while(dashEchoes.Count > 0 && time - dashEchoes[0].born >= EchoLifetime)
            dashEchoes.RemoveAt(0);

        if(!fast || (pos - previousPos).sqrMagnitude < .001f || time - lastEchoTime < EchoInterval)
            return;

        dashEchoes.Add(new DashEcho { position = previousPos, born = time, health = hp });
        lastEchoTime = time;
    }

    void TakeDamage()
    {
        if(hp <= 0 || time < shield) return;
        squashVelocity += new Vector2(-4, 4);
        int piece = PlayerPieceOrder[MaxHealth - hp];
        Vector2 corner = pos + new Vector2(-9 + piece % 3 * 6, -9 + piece / 3 * 9);
        for(int row = 0; row < 3; row++)
        {
            for(int column = 0; column < 2; column++)
            {
                Vector2 center = corner + new Vector2(column * 3 + 1.5f, row * 3 + 1.5f);
                Vector2 outward = (center - pos).normalized;
                playerFragments.Add(new PlayerFragment
                {
                    position = center,
                    velocity = outward * (65 + row * 19 + column * 13) + new Vector2(0, -35),
                    born = fragmentTime,
                    spin = (column == 0 ? -1 : 1) * (180 + row * 95)
                });
            }
        }
        dashEchoes.Clear();
        shield = time + 1.3f;
        if(--hp == 0) music.Stop();
    }
    static void Box(float x,float y,float w,float h,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }
    void DrawDashEchoes(float cameraY = 0)
    {
        foreach(DashEcho echo in dashEchoes)
        {
            float fade = Mathf.Clamp01(1 - (time - echo.born) / EchoLifetime);
            float glowSize = Mathf.Lerp(8, 34, fade);
            float squareSize = Mathf.Lerp(4, 18, fade);
            Color glow = new Color(Mint.r, Mint.g, Mint.b, .14f * fade);
            Color afterimage = new Color(Mint.r, Mint.g, Mint.b, .65f * fade * fade);
            float y = echo.position.y - cameraY;
            Box(echo.position.x - glowSize / 2, y - glowSize / 2, glowSize, glowSize, glow);
            DrawPlayerPieces(new Vector2(echo.position.x, y), squareSize, echo.health, afterimage);
        }
    }
    void CreatePlayerShapes()
    {
        const int resolution = 64;
        const float pixelSize = 18f / resolution;
        const float cornerRadius = 3;
        for(int health = 1; health <= MaxHealth; health++)
        {
            bool[] attached = new bool[MaxHealth];
            for(int i = MaxHealth - health; i < MaxHealth; i++) attached[PlayerPieceOrder[i]] = true;
            var pixels = new Color32[resolution * resolution];
            for(int y = 0; y < resolution; y++)
            {
                for(int x = 0; x < resolution; x++)
                {
                    float localX = (x + .5f) * pixelSize - 9;
                    float localY = 9 - (y + .5f) * pixelSize;
                    int piece = Mathf.Clamp((int)((localX + 9) / 6), 0, 2)
                        + Mathf.Clamp((int)((localY + 9) / 9), 0, 1) * 3;
                    float qx = Mathf.Abs(localX) - (9 - cornerRadius);
                    float qy = Mathf.Abs(localY) - (9 - cornerRadius);
                    float distance = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude
                        + Mathf.Min(Mathf.Max(qx, qy), 0) - cornerRadius;
                    float alpha = attached[piece] ? Mathf.Clamp01(.5f - distance / pixelSize) : 0;
                    pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            }
            var shape = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = "Soft player HP " + health,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            shape.SetPixels32(pixels);
            shape.Apply(false, true);
            playerShapes[health] = shape;
        }
    }
    void DrawPlayerPieces(Vector2 center, float size, int health, Color color)
    {
        if(health <= 0 || !playerShapes[health]) return;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size / 2, center.y - size / 2, size, size), playerShapes[health]);
    }
    void DrawPlayerFragments(float cameraY)
    {
        foreach(PlayerFragment fragment in playerFragments)
        {
            float age = Mathf.Clamp(fragmentTime - fragment.born, 0, FragmentLifetime);
            float fade = 1 - age / FragmentLifetime;
            Vector2 center = fragment.position + fragment.velocity * age + new Vector2(0, 110 * age * age);
            center.y -= cameraY;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(center, Quaternion.Euler(0, 0, fragment.spin * age), Vector3.one);
            Box(-1.5f, -1.5f, 3, 3, new Color(Mint.r, Mint.g, Mint.b, fade));
            GUI.matrix = previous;
        }
    }
    void DrawPlayer(float cameraY = 0)
    {
        DrawPlayerFragments(cameraY);
        Vector2 center = new Vector2(pos.x, pos.y - cameraY);
        Matrix4x4 previous = GUI.matrix;
        Vector3 squash = new Vector3(Mathf.Clamp(playerSquash.x, .75f, 1.3f),
            Mathf.Clamp(playerSquash.y, .75f, 1.3f), 1);
        GUI.matrix = previous * Matrix4x4.TRS(center, Quaternion.identity, squash)
            * Matrix4x4.Translate(-center);
        DrawPlayerPieces(center, 18, hp,
            time < shield ? Color.white : Mint);
        GUI.matrix = previous;
    }
    void OnGUI()
    {
        if(boss == null || laserEffects == null || screenShake == null || title == null || approach == null || Event.current.type!=EventType.Repaint) return;
        var old=GUI.matrix;
        var color=GUI.color;
        GUI.depth=-100;
        float scale=Mathf.Min(Screen.width/1000f,Screen.height/560f);
        Box(0,0,Screen.width,Screen.height,new Color(.025f,.04f,.09f));
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1000*scale)/2,(Screen.height-560*scale)/2,0),Quaternion.identity,Vector3.one*scale);
        GUI.BeginGroup(new Rect(0,0,1000,560));
        if(ready)
        {
            title.Draw(TitleElapsed());
            GUI.EndGroup();
            GUI.matrix=old;
            GUI.color=color;
            return;
        }
        if(approaching)
        {
            float camera = BeatRushApproach.CameraY(pos.y);
            approach.Draw(pos, music.timeSamples / (float)SampleRate, arrivalStart >= 0);
            DrawDashEchoes(camera);
            DrawPlayer(camera);
            if(arrivalStart >= 0)
                BeatRushApproach.DrawTransition((time - arrivalStart) / BeatRushApproach.ArrivalDuration);
            if(paused)
            {
                Box(320,230,360,100,new Color(.025f,.045f,.095f,.95f));
                GUI.color=Color.white;
                var pauseStyle=new GUIStyle(GUI.skin.label){fontSize=25,alignment=TextAnchor.MiddleCenter};
                GUI.Label(new Rect(320,230,360,100),"PAUSED   /   P",pauseStyle);
            }
            GUI.EndGroup();
            GUI.matrix=old;
            GUI.color=color;
            return;
        }
        Color arenaBackground = new Color(.04f,.07f,.15f);
        Box(0,0,1000,560,arenaBackground);
        Matrix4x4 arenaMatrix = GUI.matrix;
        bool clearShown = victoryStarted && victoryElapsed >= OrbitBreakBoss.DefeatClearTime;
        float visualTime = victoryStarted ? StageDuration + victoryElapsed : time;
        Vector2 shake = paused || hp == 0 || clearShown
            ? Vector2.zero : screenShake.Offset(visualTime, visualTime - OrbitBreakBoss.IntroDuration);
        GUI.matrix = arenaMatrix * Matrix4x4.Translate(shake);
        Box(-16,-16,1032,592,arenaBackground);
        var grid=new Color(.09f,.14f,.23f);
        for(int i=-40;i<=1040;i+=40) Box(i,-16,1,592,grid);
        for(int i=-40;i<=600;i+=40) Box(-16,i,1032,1,grid);
        DrawDashEchoes();
        foreach(var b in beams)
            laserEffects.DrawBeam(b.point, b.angle, b.fire, time);
        boss.Draw(time - OrbitBreakBoss.IntroDuration, false, Mathf.Min(time, OrbitBreakBoss.IntroDuration),
            victoryStarted ? victoryElapsed : -1);
        laserEffects.DrawFragments(time);
        DrawPlayer();
        GUI.matrix=arenaMatrix;
        for(int i=0;i<MaxHealth;i++)
            Box(24+22*i,24,15,15,i<hp ? Mint : new Color(.16f,.22f,.29f));
        Box(0,554,time*1000/StageDuration,6,Mint);
        GUI.color=Color.white;
        GUI.Label(new Rect(170,20,815,30),"VIOLET WARDEN    /    120 BPM          WASD   MOVE       SPACE   DASH       P   PAUSE       M   MUTE");
        if(time < .3f)
            BeatRushApproach.DrawTransition(1 - time / .3f);
        if(clearShown && !paused)
        {
            DrawClearScreen();
        }
        else if(paused || hp==0)
        {
            const float panelY = 174;
            Box(190,panelY,620,212,new Color(.025f,.045f,.095f,.96f));
            GUI.color=Color.white;
            var style=new GUIStyle(GUI.skin.label){fontSize=36,alignment=TextAnchor.MiddleCenter};
            string heading=paused?"PAUSED":"SIGNAL LOST";
            GUI.Label(new Rect(0,panelY+10,1000,90),heading,style);
            var hint=new GUIStyle(GUI.skin.label){fontSize=18,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(0,panelY+116,1000,45),paused?"P  /  RESUME":"ENTER  /  RETRY",hint);
        }
        GUI.EndGroup();
        GUI.matrix=old;
        GUI.color=color;
    }

    void DrawClearScreen()
    {
        float progress = Mathf.Clamp01((victoryElapsed - OrbitBreakBoss.DefeatClearTime) / .25f);
        Color panel = new Color(.025f,.045f,.095f,.92f * progress);
        Box(190,174,620,212,panel);
        GUI.color = new Color(Mint.r, Mint.g, Mint.b, progress);
        var heading = new GUIStyle(GUI.skin.label)
        {
            fontSize = 52 + Mathf.RoundToInt(10 * (1 - progress)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(0,190,1000,90),"STAGE CLEAR",heading);
        GUI.color = new Color(1,1,1,progress);
        var detail = new GUIStyle(GUI.skin.label){fontSize=20,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(0,278,1000,36),"HP  "+hp+" / "+MaxHealth,detail);
        var hint = new GUIStyle(GUI.skin.label){fontSize=18,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(0,328,1000,40),"ENTER  /  RETRY",hint);
    }
}
