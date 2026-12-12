using UnityEngine;
using static UnityEngine.Mathf;

namespace EchoHeist
{
    public sealed partial class RunnerView
    {
        static readonly Color Ice=RGB(0x63efff), Gold=RGB(0xffc251), Ink=RGB(0x071024),
            White=RGB(0xf5faff), Lilac=RGB(0xc8a3ff), Grey=RGB(0xb2c7e3), Slate=RGB(0x142945), Line=RGB(0x344e72);
        static Color RGB(int code)=>RunnerMesh.RGB(code);
        static Color Dim(Color c,float a){c.a=a;return c;}
        GUIStyle display,body;
        Texture2D star;

        void InitHud()
        {
            display=new GUIStyle{font=Resources.Load<Font>("BarlowCondensed-Bold"),clipping=TextClipping.Clip};
            body=new GUIStyle{font=Resources.Load<Font>("Barlow-SemiBold"),clipping=TextClipping.Clip};
            star=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                var p=new Vector2(x-31.5f,y-31.5f);
                float a=Abs(Repeat(Atan2(p.x,p.y)+PI/5,2*PI/5)-PI/5);
                star.SetPixel(x,y,Dim(Color.white,Clamp01(32-p.magnitude*(Cos(a)+1.92f*Sin(a)))));
            }
            star.Apply(false,true);atlas=Decode(Resources.Load<TextAsset>("HeistIcons"));
            glyphs=new[]{(Texture2D)null,null,null,Bezel(0),Bezel(1),Bezel(2),Bezel(3),Bezel(4),Recharge()};
            glaze=Ramp(false);veil=Ramp(true);
        }
        static void Box(float x,float y,float w,float h,Color c,float r=0)=>
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,r);
        static void Dot(float x,float y,float r,Color c)=>Box(x-r,y-r,r*2,r*2,c,r);
        static void Bar(float x,float y,float w,float h,float deg,Color c){
            var m=GUI.matrix;
            GUI.matrix=m*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,deg),Vector3.one);
            Box(-w/2,-h/2,w,h,c,h*.15f);GUI.matrix=m;
        }
        void Text(float x,float y,float w,float h,string s,int size,Color c,bool center=false,bool regular=false)
        {
            var style=regular?body:display;
            style.fontSize=size;style.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            style.normal.textColor=c;GUI.Label(new Rect(x,y,w,h),s,style);
        }
        void Mid(float x,float y,float w,float h,string s,int size,Color c)=>Text(x,y,w,h,s,size,c,true);
        void Stars(float x,float y,int count,float d)
        {
            for(int i=0;i<3;i++) GUI.DrawTexture(new Rect(x+(i-1)*d*1.3f-d*.5f,y-d*.5f,d,d),star,ScaleMode.StretchToFill,true,0,i<count?Gold:Line,0,0);
        }
        bool Hit(float x,float y,float w,float h,bool quiet=false)
        {
            if(!click || !new Rect(x,y,w,h).Contains(tap))return false;
            click=false;if(!quiet)UiTick();return true;
        }
        bool Button(float x,float y,float w,float h,string title,bool hot=false,int size=37,int symbol=-1,bool quiet=false)
        {
            var hitbox=new Rect(x,y,w,h);
            float press=profile.Reduced || !hitbox.Contains(pressedPlace)?0:Clamp01(1-(Time.unscaledTime-pressedAt)*6);
            if(symbol<0){
                switch(title){
                    case "HOME":symbol=21;break;case "VAULTS":symbol=4;break;case "BACK":symbol=10;break;
                    case "RESTART":case "TRY AGAIN":symbol=19;break;
                    case "SETTINGS":symbol=7;break;
                    case "ACHIEVEMENTS":symbol=18;break;
                    case "LOCKER":symbol=8;break;
                    case "GUIDE":symbol=3;break;
                    case "NEXT VAULT":case "NEXT GUIDE":case "RETURN HOME":case "RESUME":case "ENTER VAULT":
                    case "MISSION DEBRIEF":case "START DAILY":case "START RELAY":case "NEXT LEG":symbol=3;break;
                }
            }
            float dip=press*5,curve=Min(25,h*.27f);
            y+=dip;
            Box(x,y+6-dip,w,h,hot?RGB(0xac5a25):Dim(Ink,.85f),curve);
            Box(x,y,w,h,hot?RGB(0xffdf8a):Color.Lerp(Line,Ice,press),curve);
            Panel(x+2,y+2,w-4,h-4,hot?Color.Lerp(Gold,White,press*.56f):Color.Lerp(RGB(0x10203b),Slate,press),curve-2);
            float pad=symbol<0?0:Min(61,h*.59f);
            if(symbol>=0){
                float tw=Min(w-pad-15,LabelWidth(title,size));
                Mark(symbol,title.Length==0?x+w*.5f:x+w*.5f-tw*.5f-pad*.5f,y+h*.5f,
                    title.Length==0?Min(w,h)*.32f:pad*.402f,hot?Ink:Ice);
            }
            Mid(x+pad,y-2,w-pad,h,title,size,hot?Ink:White);
            return Hit(hitbox.x,hitbox.y,w,h,quiet);
        }
        readonly GUIContent measure=new GUIContent();
        float LabelWidth(string s,int size){display.fontSize=size;measure.text=s;return display.CalcSize(measure).x;}
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(display==null) InitHud();
            if(page==Page.Result && game.Won && !profile.Reduced && Time.unscaledTime-changed<.65f){click=false;return;}
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(new Vector3(left,top,0),Quaternion.identity,new Vector3(scale,scale,1));
            if(!Active && page!=Page.Collection)GUI.DrawTexture(view,cover,ScaleMode.ScaleAndCrop);
            if(page!=Page.Play && page!=Page.Home && page!=Page.Collection)Box(view.x,view.y,view.width,view.height,Dim(Ink,page==Page.Result?.54f:Active?.76f:.88f));
            if(!Active && page!=Page.Home && page!=Page.Collection)GUI.DrawTexture(view,veil);
            if(!profile.Reduced && page!=Page.Play){
                float start=page==Page.Result && game.Won?.65f:0;
                float t=1-Clamp01((Time.unscaledTime-changed-start)*4.7f);
                float ease=t*t*(3-2*t);
                GUI.matrix*=Matrix4x4.Translate(new Vector3(0,22*ease,0));
            }
            if(hero && bootTime>0){
                float t=profile.Reduced?0:5f-bootTime;
                GUI.DrawTexture(view,cover,ScaleMode.ScaleAndCrop);
                Box(view.x,view.y,view.width,view.height,Dim(Ink,.74f));
                int pose=(int)(Max(0,t)*18)%12;
                GUI.DrawTextureWithTexCoords(new Rect(627,151,418,349),hero,new Rect(pose/12f,0,1/12f,1));
                Box(467,493,738,3,Mint,1);
                Mid(296,515,1080,146,"ECHO HEIST",116,White);
                Mid(409,680,854,54,"Opening the vault",32,Mint);
                GUI.matrix=matrix;return;
            }
            switch(page){
                case Page.Age: AgeScreen();break;
                case Page.Welcome: Welcome();break;
                case Page.Registration: RegistrationScreen();break;
                case Page.Google: GoogleScreen();break;
                case Page.Home: Home();break;
                case Page.Finale: Career();break;
                case Page.Club: Club();break;
                case Page.Daily: case Page.Contracts: Contracts();break;
                case Page.Controls: TouchSettings();break;
                case Page.Sound: SoundSettings();break;
                case Page.Collection: Collection();break;
                case Page.Levels: Levels();break;
                case Page.Play: PlayHud();break;
                case Page.Settings: Settings();break;
                case Page.Training: Training();break;
                case Page.Records: Records();break;
                case Page.Medals: Medals();break;
                default: Overlay();break;
            }
            float fade=1-(Time.unscaledTime-changed)/.23f;
            if(page!=Page.Result && !profile.Reduced && fade>0){
                // Keep the fade independent of menu motion and the scaled safe-area canvas.
                GUI.matrix=Matrix4x4.identity;
                Box(0,0,Screen.width,Screen.height,Dim(Ink,fade*fade*.66f));
            }
            GUI.matrix=matrix;click=false;
        }
        void Home()
        {
            GUI.DrawTexture(new Rect(view.x,view.y,978-view.x,view.height),veil,ScaleMode.StretchToFill,true,0,Dim(White,.83f),0,0);
            float offset=profile.Reduced?0:3*Sin(Time.unscaledTime*1.6f);
            var titleMatrix=GUI.matrix;
            var skew=Matrix4x4.identity;skew.m01=-.118f;skew.m03=52;
            GUI.matrix*=skew;
            for(int i=0;i<2;i++){
                float y=14+i*186+offset;
                string name=i==0?"ECHO":"HEIST";
                Text(82,y+14,688,266,name,247,Dim(Ink,.93f));
                Text(75,y+7,688,266,name,247,i==0?RGB(0x167b96):RGB(0xbd572c));
                Text(75,y,688,266,name,247,i==0?White:Gold);
            }
            GUI.matrix=titleMatrix;
            for(int j=0;j<3;j++)Bar(625+j*29,180,18,97,17,Dim(Ice,1-j*.31f));
            Motes();
            bool resume=HasSave,finished=profile.Complete && !HasSave;
            int n=resume?Clamp(PlayerPrefs.GetInt(Slot,1),1,10):profile.Next;
            Box(105,480,552,73,Dim(Ink,.83f),18);
            Mark(13,144,517,23,Gold);
            Text(181,488,468,53,finished?profile.Perfect?"ALL 50 OBJECTIVES COMPLETE":"CAMPAIGN CLEAR    /    "+profile.Progress+" OF 50":$"{n:00}    /    {Vault.Names[n-1].ToUpperInvariant()}",36,White);
            if(Button(107,578,549,101,finished?"MASTERY":resume?"RESUME HEIST":profile.Total>0?"PLAY NEXT":Joined?"START HEIST":"PLAY AS GUEST",true,48,3)){
                if(finished)Show(Page.Finale);else Select(n,resume);
            }
            if(Button(107,704,263,88,"VAULTS",false,37,4))Show(Page.Levels);
            if(Button(391,704,265,88,"DAILY HEIST",false,34,5))Show(Page.Daily);
            if(Button(107,813,263,86,"CREW",false,36,18))OpenClub();
            if(Button(391,813,265,86,"LOCKER",false,36,8))Show(Page.Collection);
            if(profile.Total>0 && (profile.LastPaid<Today || profile.GoalRewardDay<Today)){Dot(645,711,14,Ink);Dot(645,711,9,Gold);}
            if(Button(857,49,344,83,profile.Title,false,profile.Title.Length>15?25:32,18))Show(Page.Finale);
            Mid(987,742,585,59,Joined?"PLAYER PROFILE":"Guest progress stays on this device",29,White);
            if(GooglePlayer?Button(1040,813,480,86,"MY ACCOUNT",false,32,17):GoogleButton(1040,813,480,86)){
                if(GooglePlayer)OpenClub(5);else EnterFlow(true);
            }
            if(Button(1217,49,214,83,profile.Total+" / 30",false,34,13))Show(Page.Medals);
            Panel(1448,49,135,83,Dim(Ink,.93f),22);Mark(7,1516,90,29,Ice);
            if(Hit(1448,49,135,83)){back=Page.Home;Show(Page.Settings);}
        }
        bool Header(string name,string info,Page destination)
        {
            int id=page==Page.Levels?4:page==Page.Daily?5:page==Page.Contracts?9:page==Page.Medals?18:page==Page.Records?6:page==Page.Collection?8:page==Page.Finale?13:page==Page.Controls?17:7;
            Panel(88,51,90,90,Slate,24);Mark(id,133,96,31,Mint);
            Text(206,40,1118,103,name,75,White);
            Text(91,153,1492,48,info,30,Grey,false,true);
            if(Button(1355,61,222,84,"BACK")){Show(destination);return true;}return false;
        }
        void Levels()
        {
            if(Header(browsingPractice?"PRACTICE":"VAULT NETWORK",browsingPractice?"Try any vault with unlimited lives or take over a route guide. Your save stays safe.":"Earn stars for escaping, beating the target and taking no damage. Contracts pay 50 credits.",Page.Home))return;
            if(Button(1014,61,315,84,browsingPractice?"CAMPAIGN":"PRACTICE",browsingPractice,33)){
                browsingPractice=!browsingPractice;focusVault=Min(focusVault,profile.Unlocked-1);
            }
            // The district route follows the same serpentine order as the cards.
            for(int k=0;k<9;k++){
                int ax=220+(k<5?k:9-k)*307,ay=k<5?304:490;
                Color rail=profile.Stars[k]>0?Mint:Line;
                if(k==4)Box(ax-4,ay+86,8,24,rail,4);
                else Box(ax+(k<5?132:-179),ay,47,7,rail,3);
            }
            for(int i=0;i<10;i++){
                int x=220+(i<5?i:9-i)*307,y=i<5?304:490;
                bool open=browsingPractice || i<profile.Unlocked,active=i==focusVault;
                Color tint=i<3?Ice:i<6?Gold:Lilac;
                float pulse=profile.Reduced?0:Sin(Time.unscaledTime*3);
                Box(x-138,y-80,276,171,active?Gold:open?Line:Dim(Line,.45f),23);
                Panel(x-135,y-77,270,165,active?RGB(0x293d54):open?RGB(0x122743):RGB(0x0b182c),20);
                if(active)Box(x-77,y-81,154,6,Color.Lerp(Gold,White,.36f+.31f*pulse),3);
                Mid(x-125,y-68,83,65,(i+1).ToString("00"),48,active?Gold:open?tint:Grey);
                if(open)Stars(x+49,y-35,profile.Stars[i],31);
                else Mark(12,x+89,y-35,19,Line);
                Mid(x-130,y-10,260,52,Vault.Names[i].ToUpperInvariant(),32,open?White:Grey);
                if(open){
                    bool got=(profile.Contracts&(1<<i))!=0;
                    Mark(got?11:20,x-83,y+59,14,got?Mint:tint);
                    Text(x-60,y+38,183,41,got?"CONTRACT":Vault.Par[i]+"s TARGET",25,got?Mint:tint);
                }else Mid(x-125,y+38,250,41,"LOCKED",23,Line);
                if(open && Hit(x-138,y-80,276,171))focusVault=i;
            }
            int n=focusVault,id=profile.Mode*10+n;
            Panel(86,606,1498,149,Slate,22);
            Blueprint(n,99,620,259);
            int flag=1<<n;
            bool complete=(profile.Contracts&flag)!=0;
            Text(376,622,744,57,(complete?"DONE    /    ":"")+HeistProfile.Brief[n],33,complete?Ice:White);
            Text(376,677,740,57,loot[n]+" GEMS   /   "+Vault.Par[n]+"s   /   "+(profile.Best[id]==0?"NO BEST":(profile.Times[id]*.001f).ToString("F2")+"s BEST")+"   /   CACHE "+((profile.Caches&flag)!=0?"FOUND":"HIDDEN"),28,Ice);
            if(Button(1085,636,194,90,"GUIDE",false,32)){pace=1;StartRun(n+1,watch:true);return;}
            if(Button(1293,636,269,90,(browsingPractice?"TRY ":"PLAY ")+(n+1).ToString("00"),true)){
                if(browsingPractice)StartRun(n+1,training:true);else Select(n+1);
            }
            Modes(774);
        }
        void Modes(int y)
        {
            for(int i=0;i<3;i++){
                string t=HeistProfile.Modes[i]+(page==Page.Levels && browsingPractice?"    /    UNLIMITED":i==0?"    /    UNLIMITED":i==1?"    /    3 LIVES":"    /    1 LIFE");
                if(Button(85+i*511,y,480,94,t,profile.Mode==i,34)){profile.Mode=i;SavePrefs();}
            }
        }
        void Settings()
        {
            if(Header("SETTINGS","Applies immediately. Difficulty changes on your next heist.",back))return;
            for(int i=0;i<8;i++){
                bool on=i==0?profile.Audio:i==1?profile.Buzz:i==2?profile.Mirror:i==3?profile.Fixed:i==4?profile.Assist:i==5?profile.Large:i==6?profile.Saver:profile.Reduced;
                string t=i==0?"Game audio":i==1?(hasMotor?"Haptics":"Haptics unavailable"):i==2?"Left-handed actions":i==3?"Fixed joystick":i==4?"Auto-jump assist":i==5?"Larger buttons":i==6?"Battery saver  /  30 fps":"Reduce effects";
                int x=88+(i%2)*762,y=220+(i/2)*100;
                Panel(x,y,731,86,Dim(Slate,.92f),19);
                Mark(i==0?22:i==1?23:i==2?9:i==3?17:i==4?0:i==5?30:i==6?1:2,x+44,y+43,23,on?Mint:Grey);
                Text(x+89,y,485,86,t,32,White,false,true);
                Box(x+598,y+17,104,52,on?Mint:Line,26);
                Dot(x+(on?675:625),y+43,20,on?Ink:White);
                if(on)Mark(24,x+625,y+43,14,Ink);
                if(i==1 && !hasMotor){Box(x+578,y+8,139,70,Slate,12);Mid(x+578,y+8,139,70,"—",30,Grey);continue;}
                if(Hit(x,y,731,86,i<2)){
                    switch(i){
                        case 0:case 1:Master(i,!on);break;
                        case 2:profile.Mirror=!on;break;case 3:profile.Fixed=!on;break;
                        case 4:profile.Assist=!on;if(game!=null){game.AutoJump=!guide && (Campaign || practice) && (game.Mode==0 || profile.Assist);if(game.AutoJump && game.Mode>0)eligible=false;}break;
                        case 5:if(!profile.SetLarge(!on)){conflictUntil=Time.unscaledTime+2;Show(Page.Controls);return;}break;case 6:profile.Saver=!on;break;case 7:profile.Reduced=!on;break;
                    }
                    SavePrefs();art.Quiet=profile.Saver || profile.Reduced;
                }
            }
            if(Button(88,635,486,89,"TOUCH LAYOUT",false,34,17))Show(Page.Controls);
            if(Button(593,635,486,89,profile.Race?"BEST GHOST   /   ON":"BEST GHOST   /   OFF",profile.Race,32)){profile.Race=!profile.Race;if(back==Page.Pause && !guide)ResetRival();SavePrefs();}
            if(Button(1098,635,483,89,"HOW TO PLAY")) {requested=0;Show(Page.Training);}
            Modes(742);
            if(Button(88,847,439,76,profile.Wide?"WIDE CAMERA":"STANDARD CAMERA",profile.Wide,27)){profile.Wide=!profile.Wide;snap=true;SavePrefs();}
            if(Button(547,847,436,76,profile.Shake?"SHAKE   /   ON":"SHAKE   /   OFF",profile.Shake,27)){profile.Shake=!profile.Shake;SavePrefs();}
            if(Button(1003,847,578,76,"SOUND & HAPTICS",false,29,22))Show(Page.Sound);
        }
        void Training()
        {
            Text(92,44,1300,103,requested>0?"OPERATION DAYBREAK":"HOW TO PLAY",87,White);
            Text(96,147,1470,54,requested>0?"Steal back the city’s power. Collect every gold crystal and reach the glowing exit.":"Collect the crystals, activate amber pads and link violet pairs to unlock the exit.",33,Gold,false,true);
            string[] titles={"MOVE","CLIMB","JUMP","DASH","ECHO","SURVIVE"};
            string[] tips={"Drag the left side to run.\nRelease to brake.","Move up or down to grab a ladder.\nJump off or hold sideways to drop.","Hold Jump for more height.\nA quick tap clears small gaps.","Dash through patrols to stun them.\nWait for the button to refill.","Echo repeats your last 3.6 seconds.\nSplit up to link violet pads.","Avoid red traps and deep pits.\nA lower platform is a safe landing."};
            if(profile.Mirror)tips[0]=tips[0].Replace("left","right");
            for(int i=0;i<6;i++){
                int x=92+i%2*757, y=239+i/2*163;
                Panel(x,y,728,143,Dim(Slate,.94f),24);
                Mark(i==0?17:i==1?16:i==5?27:i-2,x+87,y+49,33,i==2?Mint:i==3?Blue:i==4?Lilac:Ice);
                Mid(x+5,y+81,164,45,titles[i],29,White);
                Text(x+182,y,539,140,tips[i],29,White,false,true);
            }
            if(!Input.touchSupported)Mid(90,714,1492,58,"KEYBOARD     /     WASD OR ARROWS     •     SPACE  JUMP     •     SHIFT  DASH     •     E  ECHO     •     P  PAUSE",29,Grey);
            if(Button(502,790,667,99,requested>0?"ENTER VAULT":"GOT IT",true,42)){
                profile.Trained=true;SavePrefs();
                if(requested>0)StartRun(requested,restoring);else Show(Page.Settings);
            }
        }
        bool legacy;
        void Records()
        {
            if(Header("PERSONAL LEADERBOARD","Top five campaign scores on this device. Ties go to the faster escape.",Page.Home))return;
            for(int i=0;i<3;i++)if(Button(89+i*505,223,478,81,HeistProfile.Modes[i],aim==i))aim=i;
            if(profile.LegacyRuns?.Length==15 && profile.LegacyRoutes?.Length==15 && profile.LegacyMillis?.Length==15){
                if(Button(89,790,353,91,legacy?"CURRENT":"1.4 ARCHIVE",legacy,29))legacy=!legacy;
            }else legacy=false;
            var runs=legacy?profile.LegacyRuns:profile.Runs;
            var routes=legacy?profile.LegacyRoutes:profile.Routes;
            var millis=legacy?profile.LegacyMillis:profile.Millis;
            for(int i=0;i<5;i++){
                int j=aim*5+i, y=338+i*83;bool has=runs[j]>0 && routes[j]>0 && routes[j]<=10;
                Panel(89,y,1491,73,has && i==0?RGB(0x4a3828):Dim(Slate,.81f),16);
                if(has)Mark(i==0?6:13,220,y+36,22,i==0?Gold:Ice);
                Mid(112,y,100,70,"0"+(i+1),36,i==0?Gold:Ice);
                Text(260,y,600,70,has?Vault.Names[routes[j]-1]:"Finish a vault to rank here",32,has?White:Grey,false,true);
                if(has){Mid(880,y,270,70,(millis[j]/1000f).ToString("F2")+" s",36,White);Mid(1190,y,340,70,runs[j]+" PTS",39,Gold);}
            }
            if(Button(490,790,692,91,"ACHIEVEMENTS",true))Show(Page.Medals);
            if(Button(1210,790,366,91,"CREW RANKS"))OpenClub(1);
        }
        static readonly int[] BadgeMarks={13,27,1,2,20,5,6,18,28,26,4,11,2,9,27,16,20,17,5,26,9,13,8,6};
        void Medals()
        {
            if(Header("ACHIEVEMENTS",profile.Total+" / 30 stars     •     "+profile.Clears+" escapes     •     "+profile.Clean+" clean runs     •     Tap a badge to pin it",Page.Home))return;
            for(int row=0;row<8;row++){
                int i=badgePage*8+row;
                int x=90+row%2*764,y=227+row/2*137;bool yes=(profile.Medals&(1<<i))!=0;
                Panel(x,y,724,122,profile.Pin==i+1?Line:Slate,22);
                if(profile.Pin==i+1)Box(x,y+19,6,84,Mint,3);
                if(yes && Hit(x,y,724,122)){profile.Pin=profile.Pin==i+1?0:i+1;SavePrefs();}
                Dot(x+65,y+61,43,Dim(Ink,.66f));
                Mark(yes?BadgeMarks[i]:12,x+65,y+61,yes?29:23,yes?Gold:Grey);
                Text(x+128,y+7,580,58,HeistProfile.Badges[i].ToUpperInvariant(),42,yes?Gold:White);
                Text(x+128,y+63,580,43,HeistProfile.Goals[i],29,Grey,false,true);
            }
            for(int i=0;i<3;i++)if(Button(126+i*482,795,448,84,i==0?"BASICS":i==1?"MASTERY":"CHALLENGES",badgePage==i,34))badgePage=i;
        }
    }
}
