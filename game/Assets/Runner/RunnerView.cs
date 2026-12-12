using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;
using static UnityEngine.Mathf;

namespace EchoHeist
{
    public sealed partial class RunnerView : MonoBehaviour
    {
        public TextAsset Skyline, Molten, Cover, Transit, Arctic, Orbital;
        public Shader Alloy, Backdrop, Halo;
        Camera cam;
        Texture2D cover, stage;
        int theme=-1;
        RunnerArt art;
        RunnerGame game;
        HeistProfile profile;
        enum Page { Home, Levels, Play, Pause, Result, Settings, Training, Records, Medals, Daily, Replace, Collection, Contracts, Controls, Finale, Club, Sound, Age, Google, Welcome, Registration }
        const string AgeKey="echo.device.age-band.1";
        enum AgeBand { Unknown, Under13, Teen, Adult }
        AgeBand ageBand;
        bool CanPlay=>ageBand==AgeBand.Teen || ageBand==AgeBand.Adult;
        Page page, back;
        const string Preferences="echo.profile.1", Run="echo.run.1", Slot="echo.level.1";
        const float Width=1672, Height=941;
        float scale, left, top, changed, elapsed, saved, alert, toast, activity;
        string caption="", reward="";
        int pending, requested, stickId=-1, jumpId=-1, aim;
        Vector2 tap, baseAt, axis;
        HeistRules.Stick stick;
        HeistRules.ActionQueue queued;
        bool practice, browsingPractice, guide, newMission;
        int pace=1, dragId=-1, guideSize, guideTick;
        string[] guides;
        float spin, lastDrag;
        static readonly float[] Speeds={.5f,1,2,4};
        static readonly string[] SpeedNames={"0.5x","1x","2x","4x"};
        float lastSaveClock;
        float lastDash, lastEcho;
        bool click, down, restoring;
        bool Active => page==Page.Play || page==Page.Pause || page==Page.Result;
        bool HasSave => PlayerPrefs.HasKey(Run);
        Rect view;
        float extraX,extraY;
        Vector2 rawStick;
        float StickRadius=>profile.ControlRadius(0);
        readonly float[] pressed=new float[3];
        readonly int[] tape=new int[HeistRules.TapeLimit], race=new int[HeistRules.TapeLimit];
        const string TapeKey="echo.tape.7", OldTapeKey="echo.tape.6";
        int frames, raceSize, raceFrame, tab, item, badgePage, focusVault, earned;
        bool eligible, faster;
        string guestTape;
        float turn;
        static readonly string[] Causes={"RESET","LOST IN THE PIT","CAUGHT BY PATROL","ELECTRIC ARC","CAUGHT IN PRESS","LASER GRID","TIME UP"};
        string BestTape=>"echo.fast.7."+game.Mode+"."+game.Level;
        string OldBestTape=>"echo.fast.6."+game.Mode+"."+game.Level;
        bool Campaign=>!practice && !game.Daily && !game.Weekly;
        void ResetRival(){
            raceFrame=0;art.Rival=null;
            bool legacy=guestTape==null && !PlayerPrefs.HasKey(BestTape) && PlayerPrefs.HasKey(OldBestTape);
            raceSize=!game.Continued && !guide && (practice || Campaign) && (guestTape!=null || profile.Race)?HeistRules.Decode(guestTape??PlayerPrefs.GetString(legacy?OldBestTape:BestTape,""),race):0;
            guestTape=null;
            if(raceSize>0){
                art.Rival=new RunnerGame(game.Level,game.Mode){RuleSet=legacy?6:HeistRules.Version};
                while(raceFrame<frames && raceFrame<raceSize)HeistRules.Apply(art.Rival,race[raceFrame++]);
            }
        }
        void Look(){
            art.Suit=profile.Style>0?5+profile.Style:profile.Suit;art.Armor=profile.Style>0?4+profile.Style:profile.Gear[1];art.Visor=profile.Gear[2];
            art.Trail=profile.Gear[3];art.Projection=profile.Gear[4];art.Emote=profile.Gear[5];
        }
        float Side(float x)=>profile.Mirror?Width-x:x;
        Vector2 ControlAt(int i){
            float x=profile.Touch[i*5+3]-extraX;
            return new Vector2(Side(i==0?x:Width-x),profile.Touch[i*5+4]+extraY);
        }
        Vector2 ActionAt(int i)=>ControlAt(i+1);
        float Radius(int i)=>profile.ControlRadius(i+1);
        Vector2 Pad=>ControlAt(0);
        int ControlHit(Vector2 p,int first){
            int found=-1;float best=float.MaxValue;
            for(int i=first;i<4;i++){
                float dist=Vector2.Distance(p,ControlAt(i)),edge=dist-profile.ControlRadius(i);
                if(dist<=profile.HitRadius(i) && edge<best){found=i;best=edge;}
            }
            return found;
        }
        Texture2D Decode(TextAsset image)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            if(!tex.LoadImage(image.bytes,true))throw new InvalidOperationException("Invalid backdrop");
            return tex;
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern float EchoInset(int edge);
        [DllImport("__Internal")] static extern string EchoReturnLink();
        [DllImport("__Internal")] static extern void EchoReport(int page,int level,int score,int count,int x,int y,int flags,int lives);
        void LateUpdate()
        {
            EchoReport((int)page,game?.Level??0,game?.Score??0,game?.Count??0,(int)(game?.X??0),(int)(game?.Y??0),
                  game==null?0:(art.Rival!=null?16:0)|(game.Echo>0?1:0)|(game.DashCooldown>0?2:0)|(game.Climbing>=0?4:0)|(game.Ground<0?8:0),game?.Lives??0);
        }
#endif
        void Awake()
        {
            profile=new HeistProfile();
            try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Preferences,"{}"),profile); }
            catch(ArgumentException){ profile=new HeistProfile(); }
            if(!profile.Valid) profile=new HeistProfile();
            profile.InitTouch();
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Screen.fullScreen=true;
            Screen.autorotateToPortrait=Screen.autorotateToPortraitUpsideDown=false;
            Screen.autorotateToLandscapeLeft=Screen.autorotateToLandscapeRight=true;
            Screen.orientation=ScreenOrientation.AutoRotation;
#endif
            cam=gameObject.AddComponent<Camera>();
            cam.transform.position=new Vector3(836,-470.5f,-2000);cam.orthographic=true;cam.orthographicSize=470.5f;
            cam.nearClipPlane=5;cam.farClipPlane=2900;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.025f,.035f,.074f);cam.allowHDR=false;
            useGUILayout=false;
            QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=2;
            art=new RunnerArt(cam,this); cover=Decode(Cover);
            Input.multiTouchEnabled=true;
            enteredAge=PlayerPrefs.GetInt(ExactAge,-1);
            ageBand=(AgeBand)PlayerPrefs.GetInt(AgeKey);
            if(!Enum.IsDefined(typeof(AgeBand),ageBand))ageBand=AgeBand.Unknown;
            InitSounds(); Fit();
            if(CanPlay)InitEligiblePlayer();
            Show(Page.Home);
            if(CanPlay && FinishingProfile)OpenRegistration();
            if(CanPlay && googleVerifier!=""){
                Show(Page.Google);googleMessage="Return from Google to finish signing in.";
                ReceiveGoogleLink(Application.absoluteURL);
#if UNITY_WEBGL && !UNITY_EDITOR
                ReceiveGoogleLink(EchoReturnLink());
#endif
            }
            Application.deepLinkActivated+=ReceiveGoogleLink;
#if UNITY_ANDROID || UNITY_IOS
            hero=Decode(Resources.Load<TextAsset>("HeistSprint"));bootTime=5f;
#endif
        }
        void InitEligiblePlayer(){
            if(profile.Season<6){
                profile.NewSeason();
                PlayerPrefs.SetString(Preferences,JsonUtility.ToJson(profile));PlayerPrefs.Save();
            }
            InitClub();
        }
        // All camera coordinates are presentation-only. Keep touch layout, simulation,
        // replay samples and the full-screen menus in their own spaces.
        Rect lens;
        bool snap=true,mapVisible;
        float trackX,trackY,vCamX,vCamY,overview,bootTime;
        Texture2D hero;
        Vector2 Project(float x,float y)=>new Vector2(view.x+(x-lens.x)*view.width/lens.width,
            view.y+(y-lens.y)*view.height/lens.height);
        void Follow(float dt){
            float ar=cam.aspect;
            float h=Min((profile.Wide?913:758)*Max(1,view.height/1050f),(profile.Wide?1860:1688)/ar);
            float w=h*ar;
            if(game.Playing || click || stickId!=-1)overview=0;
            overview=Max(0,overview-dt);
            if(overview>0){
                float f=SmoothStep(0,1,overview/.9f);
                h=Lerp(h,Max(955,1704/ar),f);w=h*ar;
            }
            bool still=snap || dt<=0 || game.Respawn>.25f;
            bool climbing=game.Climbing>=0;
            float ahead=profile.Reduced?0:Clamp(game.Vx/440,-1,1)*w*.065f;
            float x=game.X+ahead;
            float y=game.Y-57+(climbing?Sign(game.LastClimb)*h*.142f:game.Vy>360?h*.128f:0);
            if(still && (snap || game.Respawn>.25f)){trackX=game.X;trackY=game.Y-82;vCamX=vCamY=0;}
            // Do not ride a one-storey hop up and down.
            float dead=climbing?.035f:game.Ground<0 && game.Vy<300?.29f:.12f;
            float tx=Clamp(trackX,x-w*.113f,x+w*.113f);
            float ty=Clamp(trackY,y-h*dead,y+h*dead);
            if(!still){
                trackX=SmoothDamp(trackX,tx,ref vCamX,.18f,2400,dt);
                trackY=SmoothDamp(trackY,ty,ref vCamY,game.Vy>330?.084f:climbing?.128f:.17f,2850,dt);
            }
            float side=Max(0,(w-Width)*.5f);
            float cx=Clamp(trackX,w*.5f-side,Width-w*.5f+side);
            float low=game.Ascending?game.Map.Top:-30;
            // Keep a stable runway above the thumbs. Chasing an active stick here causes camera oscillation.
            float reserve=Clamp(Height-Pad.y+StickRadius+22,300,354);
            float floorPad=(view.yMax-Height-extraY+reserve)*h/view.height;
            float high=game.Map.Bottom+floorPad;
            float cy=Clamp(trackY,Min((high+low)*.5f,low+h*.5f),Max((high+low)*.5f,high-h*.5f));
            // Account for asymmetric camera islands, the HUD and gesture strip even at world limits.
            float mx=72*w/Width;
            cx=Clamp(cx,game.X-w*.5f+mx+(view.xMax-Width-extraX)*w/view.width,
                        game.X+w*.5f-mx+(view.xMin+extraX)*w/view.width);
            cy=Clamp(cy,game.Y-h*.5f+floorPad,
                        game.Y+h*.5f+(view.yMin+extraY-102)*h/view.height-125);
            if(profile.Shake && !profile.Reduced && !profile.Saver && alert>0 && dt>0 && !snap)
                cx+=Sin(alert*92)*Min(3,alert*8);
            lens=new Rect(cx-w*.5f,cy-h*.5f,w,h);
            cam.orthographicSize=h*.5f;
            cam.transform.position=new Vector3(cx,-cy,-2000);
            art.Lens(lens);
            snap=false;
        }
        void Fit()
        {
            float w=Screen.width,h=Screen.height;
            if(w<1 || h<1)return;
            Rect s=Screen.safeArea;
#if UNITY_WEBGL && !UNITY_EDITOR
            s=Rect.MinMaxRect(w*EchoInset(0),h*EchoInset(3),w*(1-EchoInset(2)),h*(1-EchoInset(1)));
#endif
            if(s.width<1 || s.height<1)s=new Rect(0,0,w,h);
            float fit=Min(s.width/Width,s.height/Height);
            float origin=s.center.x-Width*fit*.5f, start=h-s.center.y-Height*fit*.5f;
            float dx=Max(0,(s.width/fit-Width)*.5f),dy=Max(0,(s.height/fit-Height)*.5f);
            if(scale==fit && dx==extraX && dy==extraY && origin==left && start==top && Approximately(view.width*scale,w) && Approximately(view.height*scale,h))return;
            left=origin;top=start;scale=fit;
            view=new Rect(-left/fit,-top/fit,w/fit,h/fit);
            extraX=dx;extraY=dy;
            // Only the interaction bounds are inset. The orthographic frustum spans every pixel.
            cam.rect=new Rect(0,0,1,1);
            cam.orthographicSize=view.height*.5f;cam.aspect=w/h;
            cam.transform.position=new Vector3(view.center.x,-view.center.y,-2000);
            snap=true;
            stickId=jumpId=-1;stick=default;axis=rawStick=knobVector=Vector2.zero;pending=0;queued=default;
            EndLayoutEdit();
        }
        void Show(Page target)
        {
            if(!CanPlay)target=Page.Age;
            else if(target==Page.Home && FinishingProfile)target=Page.Registration;
            else if(target==Page.Home && NeedChoice)target=Page.Welcome;
            mapVisible=hintVisible=receiptVisible=false;
            if(target==Page.Home || target==Page.Levels)guestTape=null;
            if(target==Page.Collection || target==Page.Home){
                cam.orthographicSize=view.height*.5f;
                cam.transform.position=new Vector3(view.center.x,-view.center.y,-2000);
            }
            var previous=page;
            page=target;RefreshMix();
            if(previous!=target && target!=Page.Result && target!=Page.Pause)NavigateSound();
            changed=Time.unscaledTime; click=down=false;pending=0;stickId=jumpId=-1;
            EndLayoutEdit();axis=rawStick=knobVector=Vector2.zero;stick=default;queued=default;elapsed=0;
            Application.targetFrameRate=profile.Saver || page!=Page.Play ? 30:60;
            art.Quiet=profile.Saver || profile.Reduced; Look();
            dragId=-1;
            if(target==Page.Collection){item=profile.Equipped(tab);turn=spin=0;}
            if(target==Page.Levels){browsingPractice=false;focusVault=profile.Pursuit-1;}
            if(target==Page.Medals)badgePage=0;
        }
        void SavePrefs(){ PlayerPrefs.SetString(Preferences,JsonUtility.ToJson(profile));if(CanPlay && !Joined)PlayerPrefs.SetInt(GuestProgress,1);DirtyClub(); PlayerPrefs.Save(); }
        void Store()
        {
            if(game==null || !Campaign || game.Won || game.Failed && !game.CanContinue)return;
            lastSaveClock=game.Clock;
            PlayerPrefs.SetInt(Slot,game.Level);
            PlayerPrefs.SetString(TapeKey,eligible?HeistRules.Encode(tape,frames):"");
            PlayerPrefs.SetString(Run,JsonUtility.ToJson(game));PlayerPrefs.Save();saved=Time.unscaledTime;
        }
        void Forget(){PlayerPrefs.DeleteKey(OldTapeKey);PlayerPrefs.DeleteKey(TapeKey);PlayerPrefs.DeleteKey(Run);PlayerPrefs.DeleteKey(Slot);}
        void StartRun(int level,bool resume=false,bool timed=false,int relay=-1,bool training=false,bool watch=false)
        {
            guide=watch;
            practice=training || watch;
            newMission=false;
            if(watch){
                if(guides==null)guides=Resources.Load<TextAsset>("HeistRoutes").text.Trim().Split('\n');
                guideSize=HeistRules.Decode(guides[level-1],race);
                guideTick=0;
                if(guideSize==0)guide=false;
            }
            game=new RunnerGame(level,guide || timed || relay>=0?1:profile.Mode,timed){Weekly=relay>=0,Leg=relay};
            if(resume) {
                try {
                    game.RuleSet=6; // absent in builds before 15
                    JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Run),game);
                    if(game.RuleSet!=6 && game.RuleSet!=HeistRules.Version)throw new ArgumentException();
                    game.Upgrade();
                    if(game.Level!=level || game.Weekly || game.Won || game.Failed && !game.CanContinue || game.Daily || game.checkpoint<0 || game.checkpoint>=game.Deck.Length ||
                      game.Written<0 || game.Read<0 || game.Read>game.ReplayEnd || game.ReplayEnd>game.Written ||
                      game.Ground< -1 || game.Climbing< -1 || game.Gems?.Length!=game.Map.Gems.Count ||
                      game.History?.Length!=216 || game.Bots?.Length!=game.Map.Bots.Count ||
                      game.Panels?.Length!=game.Deck.Length || game.Ground>=game.Deck.Length ||
                      game.Climbing>=game.Ladders.Length || game.Mode<0 || game.Mode>2)throw new ArgumentException();
                    game.RestoreDeck();
                } catch(ArgumentException) { game=new RunnerGame(level,profile.Mode); resume=false; }
            }
            if(practice)game.Lives=-1;
            game.Day=HeistProfile.Today;game.AutoJump=!guide && (practice || Campaign) && (profile.Assist || game.Mode==0); game.Emit=Feedback;
            frames=resume?HeistRules.Decode(PlayerPrefs.GetString(TapeKey,""),tape):0;
            eligible=game.RuleSet==HeistRules.Version && !game.Continued && !game.Failed && (!resume || !game.Playing || frames>0) && (!game.AutoJump || game.Mode==0);
            ResetRival();art.Victory=0;
            ResetNearby();
            if(theme!=game.Map.Theme)
            {
                theme=game.Map.Theme; if(stage!=null)Destroy(stage);
                stage=Decode(theme==0?Skyline:theme==1?Transit:theme==2?Molten:theme==3?Arctic:Orbital);
            }
            art.SetLevel(stage,game);
            snap=true;
            overview=!resume && !profile.Reduced && !guide && !practice && !timed && relay<0 && (profile.IntroMask&(1<<level))==0?1.1f:0;
            if(overview>0){profile.IntroMask|=1<<level;SavePrefs();}
            Follow(0);
            reward="";alert=toast=0;activity=0;
            lastDash=lastEcho=0;
            for(int k=0;k<3;k++)pressed[k]=-10;
            ResetReadouts();
            ResetHintClock();
            if(Campaign)Store();
            Show(game.CanContinue?Page.Result:Page.Play);
        }
        void Select(int n,bool resume=false)
        {
            requested=n;restoring=resume;
            if(!resume && HasSave) {Show(Page.Replace);return;}
            if(!profile.Trained){profile.Trained=true;SavePrefs();}
            StartRun(n,resume);
        }
        [Preserve] public void Suspend()
        {
            EndLayoutEdit();
            if(page==Page.Play) { Store(); Show(Page.Pause); }
        }
        void OnApplicationFocus(bool focus){lostFocus=!focus;HandleInterruption();}
        void OnApplicationPause(bool pause){appPaused=pause;HandleInterruption();}
        void HandleInterruption(){
            if(lostFocus || appPaused){EndLayoutEdit();Suspend();}
            RefreshMix();
        }
        void OnApplicationQuit(){EndLayoutEdit();if(page==Page.Play)Store();}
        void OnDestroy(){Application.deepLinkActivated-=ReceiveGoogleLink;foreach(var diagram in diagrams)if(diagram)Destroy(diagram);if(glyphs!=null)foreach(var glyph in glyphs)if(glyph)Destroy(glyph);if(atlas)Destroy(atlas);if(glaze)Destroy(glaze);if(veil)Destroy(veil);if(star)Destroy(star);art?.Dispose();if(googleButton)Destroy(googleButton);if(hero)Destroy(hero);if(cover)Destroy(cover);if(stage)Destroy(stage);DisposeSounds();}
        void Finish()
        {
            goalPrize=weekPrize=0;
            if(practice){earned=0;faster=false;reward=guide?"GUIDE COMPLETE    /    TRY THIS ROUTE IN PRACTICE":"PRACTICE COMPLETE    /    NO RECORDS SAVED";Show(Page.Result);return;}
            if(Campaign){
                if(game.CanContinue){eligible=false;Store();}
                else Forget();
            }
            if(game.Won && (game.Daily && game.Day!=Today || game.Weekly && HeistProfile.WeekOf(game.Day)!=HeistProfile.WeekOf(Today))){
                earned=0;faster=newMission=false;reward="EVENT ENDED    /    THIS RUN WAS PRACTICE";
                Show(Page.Result);return;
            }
            int old=profile.Credits, badges=profile.Medals, owned=profile.Owned;
            int best=profile.Times[game.Mode*10+game.Level-1];
            faster=game.Won && !game.Continued && Campaign && (best==0 || RoundToInt(game.Clock*1000)<best);
            if(game.Won){
                if(eligible && !game.Continued && frames>0){
                    var packed=HeistRules.Encode(tape,frames);
                    int raceBest=PlayerPrefs.GetInt(BestTape+".time",int.MaxValue);
                    if(Campaign && packed.Length<=18000 && game.Clock*1000<raceBest){
                        PlayerPrefs.SetString(BestTape,packed);PlayerPrefs.SetInt(BestTape+".time",RoundToInt(game.Clock*1000));
                    }
                    ReportRace(packed);
                }
                int before=profile.Contracts;
                profile.Record(game);goalPrize=profile.RecordGoals(game,Today);
                if(!CanEnterEvents || !Joined)weekPrize=profile.RecordLocalEvent(game,Today);
                if(!game.Continued)ReportMedals();
                newMission=before!=profile.Contracts;
            }
            earned=profile.Credits-old;
            reward=!game.Won?"":game.Continued?"CONTINUED    /    CLEAR ONLY    /    UNRANKED":newMission?"CONTRACT COMPLETE    /    +50 CR INCLUDED":owned!=profile.Owned?"DAILY GEAR UNLOCKED":game.Weekly && game.Leg==2?"RELAY COMPLETE    /    "+profile.WeeklyPoints+" PTS":
                game.Daily && HeistRules.Meets(game,HeistRules.Challenge(game.Day))?"DAILY BONUS    +500 PTS":"";
            if(goalPrize>0 && reward=="")reward="TODAY’S MISSIONS    /    +40 CR INCLUDED";
            if(weekPrize>0 && reward=="")reward="WEEKLY MISSIONS    /    +"+weekPrize+" CR INCLUDED";
            if(reward=="" && badges!=profile.Medals)
                for(int i=0;i<24;i++)if(((badges^profile.Medals)&(1<<i))!=0){reward="BADGE    /    "+HeistProfile.Badges[i].ToUpperInvariant();break;}
            SavePrefs();Show(Page.Result);
            if(game.Failed)PlayCue(Over,.86f,game.DeathCause==6?Damage:0,game.DeathCause==6?0:.18f);
            else if(weekPrize>0 || goalPrize>0 || badges!=profile.Medals || newMission || owned!=profile.Owned)PlayCue(Prize,.74f,0,.32f);
        }
        Vector2 Point(Vector2 p)=>new Vector2((p.x-left)/scale,(Screen.height-p.y-top)/scale);
        void Finger(int id,Vector2 p,bool start,bool end)
        {
            if(bootTime>0)return;
            if(page==Page.Controls && EditTouch(id,p,start,end))return;
            if(end && id==dragId)dragId=-1;
            if(page==Page.Collection && !end){
                if(start && p.x>470 && p.x<1160 && p.y>225 && p.y<691){dragId=id;lastDrag=p.x;}
                if(id==dragId){spin+=(p.x-lastDrag)*.56f;lastDrag=p.x;return;}
            }
            if(end){ if(stickId==id){stickId=-1;axis=rawStick=Vector2.zero;stick=default;} if(jumpId==id)jumpId=-1;return; }
            if(start)
            {
                pressedAt=Time.unscaledTime;pressedPlace=p;
                if(page!=Page.Play || guide || p.y<108-extraY && p.x>1535+extraX){tap=p;click=true;return;}
                int hit=ControlHit(p,1);
                if(hit>0){
                    int index=hit-1;pressed[index]=Time.unscaledTime;pending|=1<<index;
                    if(index==0)jumpId=id;
                    return;
                }
                if(stickId!=-1 || Side(p.x)>744 || p.y<314)return;
                Vector2 offset=p-Pad;
                if(profile.Fixed && offset.magnitude>StickRadius+24)return;
                stickId=id;
                float d=offset.magnitude/StickRadius;
                // Preserve a direct tap on an arrow. Other floating starts always begin neutral.
                bool arrow=d>.70f && d<1.04f && Min(Abs(offset.x),Abs(offset.y))<StickRadius*.19f;
                baseAt=profile.Fixed || arrow?Pad:p;
            }
            if(id!=stickId)return;
            float reach=StickRadius*.74f*100/profile.Touch[2];
            Vector2 input=(p-baseAt)/reach;
            if(!profile.Fixed && input.sqrMagnitude>1.21f){
                input=input.normalized*1.1f;
                baseAt=p-input*reach;
            }
            rawStick=Vector2.ClampMagnitude(input,1);
            stick.Move(input.x,input.y,game.Climbing>=0);
            axis=new Vector2(stick.X,stick.Y);
        }
        void Update()
        {
            Fit();click=false;
            if(bootTime>0){if(!appPaused && !lostFocus)bootTime=Mathf.Max(0,bootTime-Mathf.Min(Time.unscaledDeltaTime,.1f));return;}
            CheckEntry();
            if(entryAction!=null)return;
            if(CanPlay){GoogleTick();FetchRegistration();ClubTick();}
            int touches=Input.touchCount;
            for(int i=0;i<touches;i++){
                var t=Input.GetTouch(i);
                if(t.phase==TouchPhase.Canceled && t.fingerId==layoutId){EndLayoutEdit();continue;}
                Finger(t.fingerId,Point(t.position),t.phase==TouchPhase.Began,t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled);
            }
            if(touches==0){
                if(layoutId>=0)EndLayoutEdit();
                if(stickId>=0)Finger(stickId,default,false,true);
                if(jumpId>=0)jumpId=-1;
            }
            if(touches==0 && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
                Finger(-2,Point(Input.mousePosition),Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
            Vector2 knobTarget=axis==Vector2.zero?Vector2.zero:rawStick;
            knobVector=profile.Reduced?knobTarget:Vector2.MoveTowards(knobVector,knobTarget,Time.unscaledDeltaTime*(knobTarget==Vector2.zero?13:30));
            if(Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)){
                if(hintVisible || mapVisible || receiptVisible){hintVisible=mapVisible=receiptVisible=false;return;}
                if(page==Page.Pause)Show(Page.Play);else if(page==Page.Play)Suspend();else if(page==Page.Settings || page==Page.Training)Show(back);
                else if(page==Page.Controls || page==Page.Sound)Show(Page.Settings);else Show(Page.Home);
            }
            if(page==Page.Collection){
                if(!profile.Reduced && spin==0)turn+=Time.unscaledDeltaTime;
                art.Victory=tab==5?1:0;
                art.Preview(835,682,spin-31+Sin(turn)*28,3.03f,Time.unscaledDeltaTime,!profile.Reduced && tab!=5);
            }
            if(!Active)return;
            art.Victory=page==Page.Result && game.Won?Time.unscaledTime-changed:0;
            float dt=page==Page.Play?Min(Time.unscaledDeltaTime,.12f):0;
            if(page==Page.Play)
            {
                float x=axis.x,y=axis.y;
                if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))x=-1;
                if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))x=1;
                if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))y=-1;
                if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))y=1;
                if(Input.GetKeyDown(KeyCode.Space))pending|=1;
                if(Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyDown(KeyCode.RightShift))pending|=2;
                if(Input.GetKeyDown(KeyCode.E))pending|=4;
                down=jumpId!=-1 || Input.GetKey(KeyCode.Space);
                elapsed+=dt*(guide?Speeds[pace]:1);alert-=dt;toast-=dt;
                if(game.Playing)activity+=dt;
                if(game.Respawn>0){queued=default;pending=0;}
                // Prioritize an intentional jump on a simultaneous two-finger press.
                if((pending&3)==3 && game.DashCooldown<=0)pending&=~2;
                while(elapsed>=RunnerGame.Step && !game.Won && !game.Failed){
                    elapsed-=RunnerGame.Step;
                    if(guide){
                        if(guideTick>=guideSize){
                            // A stale guide can only fall back to unranked play.
                            TakeOver();break;
                        }
                        int sample=race[guideTick++];
                        for(int i=0;i<3;i++)if((sample&(1<<(16+i)))!=0)pressed[i]=Time.unscaledTime;
                        AdvancePlayer(sample);
                        continue;
                    }
                    int actions=queued.Consume(pending,game.DashCooldown,game.EchoCooldown);
                    // Jump wins over a simultaneous ladder swipe, including when leaving a rung.
                    float steer=x;
                    if(game.Climbing>=0 && (actions&1)!=0 && Abs(steer)<.17f && Abs(rawStick.x)>.32f)steer=rawStick.x;
                    int input=HeistRules.Pack(steer,(actions&1)!=0?0:y,actions,down);
                    AdvancePlayer(input);
                    if(game.Playing){
                        if(frames<tape.Length)tape[frames++]=input;else eligible=false;
                        if(raceFrame<raceSize)HeistRules.Apply(art.Rival,race[raceFrame++]);
                        else art.Rival=null;
                    }
                    pending=0;
                }
                if(guide)pending=0;
                if(lastDash>0 && game.DashCooldown<=0)readyAt[1]=Time.unscaledTime;
                if(lastEcho>0 && game.EchoCooldown<=0)readyAt[2]=Time.unscaledTime;
                lastDash=game.DashCooldown;lastEcho=game.EchoCooldown;
                if(!game.Won && !game.Failed){NearbySounds();UpdateHintClock();}
                if(game.Won || game.Failed)Finish();
                else if(game.Playing && Campaign && game.Clock!=lastSaveClock && Time.unscaledTime-saved>6 &&
                    (game.Ground>=0 && Abs(game.Vx)<1 || Time.unscaledTime-saved>12))Store();
            }
            Follow(dt);
            art.Render(game,page==Page.Result && game.Won?Time.unscaledDeltaTime:dt);
        }
        void TakeOver()
        {
            guide=false;practice=true;game.Lives=-1;
            pending=0;elapsed=0;queued=default;axis=default;
            game.AutoJump=profile.Assist;
            ResetReadouts();caption="YOUR TURN    /    UNLIMITED LIVES";toast=2;
        }
    }
}
