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
            new GameObject("Orbit Break").AddComponent<OrbitBreakDemo>();
    }
    struct Beam { public Vector2 point; public float angle, fire; }
    struct DashEcho
    {
        public Vector2 position;
        public float born;
    }
    readonly List<Beam> beams = new List<Beam>();
    readonly List<DashEcho> dashEchoes = new List<DashEcho>();
    const float EchoLifetime = .28f;
    const float EchoInterval = .018f;
    Vector2 pos;
    float time, dash, shield;
    float lastEchoTime;
    int hp, beat;
    AudioSource music;
    OrbitBreakBoss boss;
    bool paused, ready;
    static readonly Color Mint = new Color(.55f,1,.8f);
    static readonly Color Orange = new Color(1,.36f,.2f);

    void Awake()
    {
        boss = new OrbitBreakBoss();
        music = gameObject.AddComponent<AudioSource>();
        const int rate = 24000;
        float[] data = new float[rate*32];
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
                data[i*3000+j] = s*Mathf.Clamp01((2999-j)/100f);
            }
        }
        music.clip = AudioClip.Create("Solar Tide",data.Length,1,rate,false);
        music.clip.SetData(data,0);
        ResetRound();
        ready = true;
    }
    void OnDestroy()
    {
        if(music && music.clip) Destroy(music.clip);
        boss?.Dispose();
    }
    void ResetRound()
    {
        beams.Clear();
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
        music.Play();
    }
    void Update()
    {
        if(boss == null) return;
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
        if(hp==0 || time>=32){ if(retry) Restart(); return; }
        if(pause)
        {
            paused = !paused;
            if(paused) music.Pause(); else music.UnPause();
        }
        if(paused) return;
        Vector2 direction = move.normalized;
        if(boost && direction != Vector2.zero && time-dash>=.72f) dash=time;
        float target = music.isPlaying ? music.timeSamples/24000f : 32;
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
            if((int)(time*2)>beat)
            {
                beat++;
                boss.ScheduleVolley(beat, pos);
                if(beat>=2 && beat<=62 && (beat%2==0 || beat>=48)
                    && !boss.IsSpecialAttack(beat*.5f) && !boss.IsSpecialAttack((beat+1)*.5f))
                {
                    int n=beat/2%(beat<16?2:4);
                    float angle=n==0?0:n==1?90:n==2?37:-37;
                    beams.Add(new Beam{point=pos,angle=angle,fire=(beat+1)*.5f});
                    if(beat>=32 && beat%4==0)
                        beams.Add(new Beam{point=pos,angle=angle+90,fire=(beat+1)*.5f});
                }
            }
            boss.Step(time, dt);
            if(!fast && time>=shield && boss.HitsPlayer(time, pos))
                TakeDamage();
            for(int i=beams.Count-1;i>=0;i--)
            {
                Beam b=beams[i];
                if(time>b.fire+.21f){ beams.RemoveAt(i); continue; }
                if(time<b.fire || fast || time<shield) continue;
                float a=b.angle*Mathf.Deg2Rad;
                if(Mathf.Abs(Vector2.Dot(pos-b.point,new Vector2(-Mathf.Sin(a),Mathf.Cos(a))))<39)
                    TakeDamage();
            }
        }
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
        if(boss == null || Event.current.type!=EventType.Repaint) return;
        var old=GUI.matrix;
        var color=GUI.color;
        GUI.depth=-100;
        float scale=Mathf.Min(Screen.width/1000f,Screen.height/560f);
        Box(0,0,Screen.width,Screen.height,new Color(.025f,.04f,.09f));
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1000*scale)/2,(Screen.height-560*scale)/2,0),Quaternion.identity,Vector3.one*scale);
        GUI.BeginGroup(new Rect(0,0,1000,560));
        Box(0,0,1000,560,new Color(.04f,.07f,.15f));
        var grid=new Color(.09f,.14f,.23f);
        for(int i=0;i<1000;i+=40){ Box(i,0,1,560,grid); Box(0,i,1000,1,grid); }
        DrawDashEchoes();
        var matrix=GUI.matrix;
        foreach(var b in beams)
        {
            // Draw the beam as adjacent segments within the playfield so the
            // GUI clip rectangle cannot cut off the full rotated strip.
            float rad = b.angle * Mathf.Deg2Rad;
            Vector2 axis = new Vector2(Mathf.Cos(rad),Mathf.Sin(rad));
            for(int distance=-1500;distance<=1500;distance+=40)
            {
                Vector2 point = b.point + axis*distance;
                if(point.x<-40 || point.x>1040 || point.y<-40 || point.y>600) continue;
                GUI.matrix = matrix * Matrix4x4.TRS(point, Quaternion.Euler(0,0,b.angle), Vector3.one)
                    * Matrix4x4.Translate(-point);
                Box(point.x-20,point.y-32,40.1f,64,time>=b.fire?Orange:new Color(1,.35f,.2f,.19f));
                Box(point.x-20,point.y-1,40.1f,2,time>=b.fire?Color.white:Orange);
            }
            GUI.matrix=matrix;
        }
        boss.Draw(ready ? Time.unscaledTime : time, ready);
        Box(pos.x-9,pos.y-9,18,18,time<shield?Color.white:Mint);
        if(time-dash>=.72f) Box(pos.x-4,pos.y-4,8,8,grid);
        for(int i=0;i<hp;i++) Box(24+22*i,24,15,15,Mint);
        Box(0,554,time*1000/32,6,Mint);
        GUI.color=Color.white;
        GUI.Label(new Rect(115,20,860,30),"VIOLET WARDEN    /    120 BPM          WASD   MOVE       SPACE   DASH       P   PAUSE       M   MUTE");
        if(ready || paused || hp==0 || time>=32)
        {
            float panelY = ready ? 315 : 174;
            Box(190,panelY,620,ready?155:212,new Color(.025f,.045f,.095f,.96f));
            GUI.color=Color.white;
            var style=new GUIStyle(GUI.skin.label){fontSize=36,alignment=TextAnchor.MiddleCenter};
            string title=ready?"ORBIT BREAK":paused?"PAUSED":hp==0?"SIGNAL LOST":"STAGE CLEAR";
            GUI.Label(new Rect(0,panelY+10,1000,90),title,style);
            var hint=new GUIStyle(GUI.skin.label){fontSize=18,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(0,panelY+(ready?95:116),1000,45),ready?"VIOLET WARDEN  /  ENTER TO START":paused?"P  /  RESUME":"ENTER  /  RETRY",hint);
        }
        GUI.EndGroup();
        GUI.matrix=old;
        GUI.color=color;
    }
}
