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
    }
    readonly List<Beam> beams = new List<Beam>();
    readonly List<DashEcho> dashEchoes = new List<DashEcho>();
    const float EchoLifetime = .28f;
    const float EchoInterval = .018f;
    const int SampleRate = 24000;
    const int CombatDuration = 32;
    const float StageDuration = CombatDuration + OrbitBreakBoss.IntroDuration;
    Vector2 pos;
    float time, dash, shield;
    float lastEchoTime;
    int hp, beat;
    AudioSource music;
    AudioClip stageClip, titleClip;
    BeatRushTitle title;
    double titleStartDsp;
    float titleStartRealtime;
    OrbitBreakBoss boss;
    OrbitBreakLaserEffects laserEffects;
    bool paused, ready;
    static readonly Color Mint = new Color(.55f,1,.8f);
    static readonly float[] BeamAngles = { 0, 90, 37, -37 };

    void Awake()
    {
        boss = new OrbitBreakBoss();
        title = new BeatRushTitle();
        laserEffects = new OrbitBreakLaserEffects();
        foreach(float angle in BeamAngles)
        {
            laserEffects.Prepare(angle);
            laserEffects.Prepare(angle + 90);
        }
        music = gameObject.AddComponent<AudioSource>();
        const int rate = SampleRate;
        int introSamples = (int)(rate * OrbitBreakBoss.IntroDuration);
        float[] data = new float[rate * (int)StageDuration];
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
        float[] notes = { 110, 165, 220, 330 };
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
    void OnDestroy()
    {
        if(music) music.Stop();
        if(stageClip) Destroy(stageClip);
        if(titleClip) Destroy(titleClip);
        title?.Dispose();
        boss?.Dispose();
        laserEffects?.Dispose();
    }
    void ResetRound()
    {
        beams.Clear();
        laserEffects.Reset();
        dashEchoes.Clear();
        lastEchoTime = float.NegativeInfinity;
        boss.Reset();
        pos = new Vector2(500,280);
        time = shield = beat = 0;
        dash = -1;
        hp = 3;
        paused = false;
    }
    void Restart()
    {
        ResetRound();
        ready = false;
        music.Stop();
        music.loop = false;
        music.clip = stageClip;
        music.Play();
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
        if(boss == null || laserEffects == null || title == null) return;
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
        if(ready){ if(retry) Restart(); return; }
        if(hp==0 || time>=StageDuration){ if(retry) Restart(); return; }
        if(pause)
        {
            paused = !paused;
            if(paused) music.Pause(); else music.UnPause();
        }
        if(paused) return;
        Vector2 direction = move.normalized;
        if(boost && direction != Vector2.zero && time-dash>=.72f) dash=time;
        float target = music.isPlaying ? music.timeSamples/(float)SampleRate : StageDuration;
        while(time<target && hp>0)
        {
            float dt=Mathf.Min(.01f,target-time);
            time+=dt;
            bool fast=time-dash<.15f;
            Vector2 previousPos = pos;
            pos+=direction*(fast?1050:295)*dt;
            pos.x=Mathf.Clamp(pos.x,12,988);
            pos.y=Mathf.Clamp(pos.y,12,548);
            UpdateDashEchoes(previousPos, fast);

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
            boss.Step(combatTime, dt);
            if(!fast && time>=shield && boss.HitsPlayer(combatTime, pos))
                TakeDamage();
            for(int i=beams.Count-1;i>=0;i--)
            {
                Beam b=beams[i];
                if(time>=b.fire && !b.fired)
                {
                    laserEffects.EmitFragments(b.point, b.angle, b.fire);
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

        dashEchoes.Add(new DashEcho { position = previousPos, born = time });
        lastEchoTime = time;
    }

    void TakeDamage()
    {
        shield = time + 1.3f;
        if(--hp == 0) music.Stop();
    }
    static void Box(float x,float y,float w,float h,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }
    void DrawDashEchoes()
    {
        foreach(DashEcho echo in dashEchoes)
        {
            float fade = Mathf.Clamp01(1 - (time - echo.born) / EchoLifetime);
            float glowSize = Mathf.Lerp(8, 34, fade);
            float squareSize = Mathf.Lerp(4, 18, fade);
            Color glow = new Color(Mint.r, Mint.g, Mint.b, .14f * fade);
            Color afterimage = new Color(Mint.r, Mint.g, Mint.b, .65f * fade * fade);
            Box(echo.position.x - glowSize / 2, echo.position.y - glowSize / 2, glowSize, glowSize, glow);
            Box(echo.position.x - squareSize / 2, echo.position.y - squareSize / 2, squareSize, squareSize, afterimage);
        }
    }
    void OnGUI()
    {
        if(boss == null || laserEffects == null || title == null || Event.current.type!=EventType.Repaint) return;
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
        Box(0,0,1000,560,new Color(.04f,.07f,.15f));
        var grid=new Color(.09f,.14f,.23f);
        for(int i=0;i<1000;i+=40){ Box(i,0,1,560,grid); Box(0,i,1000,1,grid); }
        DrawDashEchoes();
        foreach(var b in beams)
            laserEffects.DrawBeam(b.point, b.angle, b.fire, time);
        laserEffects.DrawFragments(time);
        boss.Draw(time - OrbitBreakBoss.IntroDuration, false, Mathf.Min(time, OrbitBreakBoss.IntroDuration));
        Box(pos.x-9,pos.y-9,18,18,time<shield?Color.white:Mint);
        if(time-dash>=.72f) Box(pos.x-4,pos.y-4,8,8,grid);
        for(int i=0;i<hp;i++) Box(24+22*i,24,15,15,Mint);
        Box(0,554,time*1000/StageDuration,6,Mint);
        GUI.color=Color.white;
        GUI.Label(new Rect(115,20,860,30),"VIOLET WARDEN    /    120 BPM          WASD   MOVE       SPACE   DASH       P   PAUSE       M   MUTE");
        if(paused || hp==0 || time>=StageDuration)
        {
            const float panelY = 174;
            Box(190,panelY,620,212,new Color(.025f,.045f,.095f,.96f));
            GUI.color=Color.white;
            var style=new GUIStyle(GUI.skin.label){fontSize=36,alignment=TextAnchor.MiddleCenter};
            string heading=paused?"PAUSED":hp==0?"SIGNAL LOST":"STAGE CLEAR";
            GUI.Label(new Rect(0,panelY+10,1000,90),heading,style);
            var hint=new GUIStyle(GUI.skin.label){fontSize=18,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(0,panelY+116,1000,45),paused?"P  /  RESUME":"ENTER  /  RETRY",hint);
        }
        GUI.EndGroup();
        GUI.matrix=old;
        GUI.color=color;
    }
}
