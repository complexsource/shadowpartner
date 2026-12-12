using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace EchoHeist
{
    public sealed partial class RunnerView
    {
        static readonly string[] Panels={"EVENTS","RANKS","FRIENDS","RACES","OUTFITS","ACCOUNT"};
        static readonly string[] Difficulties={"RELAXED","NORMAL","EXPERT"};
        static readonly string[] Contests={"VAULT","DAILY","WEEKLY"};
        static readonly int[] Emblems={13,18,5,8,9,6};
        void OpenClub(int tab=0){
            Show(Page.Club);banner="";filterMode=profile.Mode;filterVault=Clamp(profile.Next,1,profile.Unlocked);
            ChangeTab(tab);if(Joined && !busy && section==0)Sync();
        }
        void ChangeTab(int index){
            ClearSafety();section=index;secret=confirm="";banner="";signIn=false;offset=0;rows=Array.Empty<Row>();wardrobe=profile.Style;
            signInLink="";
            if(Joined && CanShare && index>=1 && index<=3)ListRows();
            if(index==5 && Joined && !OnlineAllowed)CheckAccess();
        }
        void Portrait(float x,float y,int index,int size){
            int i=Clamp(index,0,5);
            Color tint=RGB(HeistProfile.Tints[i+1]);
            Dot(x,y,size,Dim(tint,.21f));Dot(x,y,size*.84f,Ink);Mark(Emblems[i],x,y,size*.62f,tint);
        }
        void Club(){
            if(Header("CREW",busy?"Connecting...":!OnlineAllowed?(banner!=""?banner:"Offline guest    /    Progress stays on this device."):clash?"Two saves found. Open Account to choose which progress to keep.":banner!=""?banner:
                Ready?(IsLocal?"Local server":"Connected")+"    /    "+me.name+"    /    "+me.id:Joined?"Offline    /    Progress will sync when you reconnect":"Play offline or join a crew to back up your progress.",Page.Home))return;
            Panel(88,222,322,666,Dim(Slate,.96f),28);
            for(int i=0;i<6;i++){
                int y=246+i*104;
                if(section==i){Box(102,y,293,89,Line,18);Box(102,y+18,5,53,Mint,2);}
                Mark(i==0?5:i==1?6:i==2?18:i==3?3:i==4?8:17,151,y+45,24,section==i?Mint:Grey);
                Text(199,y,188,89,Panels[i],34,section==i?White:Grey);
                if(Hit(102,y,293,89)){ChangeTab(i);return;}
            }
            if(safety!=SafetyView.Closed && Ready)SafetyPanel();
            else if(section==0)Events();
            else if(section==4)Outfits();
            else if(!Joined)ConnectPanel();
            else if(privateGoogle && section!=5)PrivateOnlinePanel();
            else if(!OnlineAllowed || !CanShare && section!=5)PrivacyPanel();
            else if(section==5)AccountPanel();
            else if(!Ready)ConnectPanel();
            else if((section==2 || section==3) && !FriendsEnabled){
                Panel(438,222,1142,666,Slate,26);
                Mark(12,1006,349,48,Ice);
                Mid(464,440,1089,79,"FRIENDS ARE OFF",48,White);
                Mid(477,539,1062,58,"Invites and replay races require both players to opt in.",33,Grey);
                if(Button(657,679,689,94,"PRIVACY & SAFETY",true,34))OpenPrivacy();
            }else Table();
        }
        void PrivateOnlinePanel(){
            Panel(438,222,1142,666,Slate,26);
            if(admission!=null && admission.competitionReview){
                Mid(462,346,1095,92,"ONLINE COMPETITION",48,White);
                Mid(467,454,1080,75,"Confirm your eligibility to enter events in an approved region.",31,Grey);
                if(Button(566,622,439,86,"CHECK ELIGIBILITY",true,31) && !busy)VerifyAge();
                if(proofSecret!="" && Button(1044,622,420,86,"ENTER CODE",false,31))Ask("admit","Private verification code");
                return;
            }
            Mid(462,391,1095,92,"ONLINE COMPETITION IS PAUSED",43,White);
            Mid(467,501,1080,70,"Play solo and keep your saves backed up with Google.",32,Grey);
            if(Button(710,661,593,91,"MY RECORDS",true,34)){aim=profile.Mode;Show(Page.Records);}
        }
        string returnCode="",retryGoogleCode="";
        bool requestGoogle;
        void ClearGoogleAttempt(){
            requestGoogle=false;retryGoogleCode=returnCode=googleVerifier=googleStart="";WriteAccess(AccountKey+"pending-google","");
            WriteAccess(AccountKey+"google-return","");
        }
        void BeginGoogle(){
            if(enteredAge<13){EnterFlow(true);return;}
            ClearGoogleAttempt();googlePaused=false;Show(Page.Google);
            googleMessage="Opening Google account selection…";requestGoogle=origin!="";
            if(!requestGoogle){googlePaused=true;googleMessage="Google sign-in needs a connection to the game service.";}
        }
        void GoogleTick(){
            if(page!=Page.Google || busy)return;
            if(returnCode!="" && googleVerifier!=""){
                string result=returnCode;returnCode="";
                if(result=="cancelled" || result=="failed"){
                    ClearGoogleAttempt();googleMessage=result=="cancelled"?"Sign-in cancelled. Your progress is safe.":"Google could not confirm sign-in. Please choose your account again.";return;
                }
                FinishGoogle(result);return;
            }
            if(!requestGoogle)return;
            requestGoogle=false;
            string platform=Application.platform==RuntimePlatform.WebGLPlayer?"web":"native";
            Call("google/start","POST","{\"eligible\":true,\"platform\":\""+platform+"\",\"age\":"+enteredAge+"}",(s,r)=>{
                if(page!=Page.Google)return;
                var reply=JsonUtility.FromJson<Reply>(s);
                if(reply.flowVersion<2 || string.IsNullOrEmpty(reply.verifier) || string.IsNullOrEmpty(reply.code)){googlePaused=true;googleMessage="This server has not enabled the new sign-in flow yet.";return;}
                googleVerifier=reply.verifier;googleStart=reply.code;
                WriteAccess(AccountKey+"pending-google",DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()+"."+googleStart+"."+googleVerifier);
                googleMessage="Choose your Google account in the browser.";
                OpenGamePage(origin+"/signin/Google?start="+googleStart);
            },status=>{
                googlePaused=status==403 || status==503;
                googleMessage=googlePaused?"Google sign-in is paused for this release.":status==429?"Too many attempts. Please wait a minute.":"Could not reach Google sign-in. Check your connection.";
            });
        }
        void ReceiveGoogleLink(string url){
            if(googleVerifier=="" || !Uri.TryCreate(url,UriKind.Absolute,out var uri))return;
            bool browser=Application.platform==RuntimePlatform.WebGLPlayer && Uri.TryCreate(config.publicGame,UriKind.Absolute,out var site) && uri.GetLeftPart(UriPartial.Authority)==site.GetLeftPart(UriPartial.Authority);
            if(!browser && !(uri.Scheme=="echoheist" && uri.Host=="signin" && uri.AbsolutePath=="/complete"))return;
            const string prefix="#echo-auth=";
            if(!uri.Fragment.StartsWith(prefix,StringComparison.Ordinal))return;
            var value=uri.Fragment.Substring(prefix.Length);
            if(value!="cancelled" && value!="failed" && !System.Text.RegularExpressions.Regex.IsMatch(value,"^[A-F0-9]{16}$"))return;
            returnCode=value;WriteAccess(AccountKey+"google-return",value);Show(Page.Google);
        }
        void FinishGoogle(string code){
            if(string.IsNullOrWhiteSpace(code)||googleVerifier=="")return;
            Call("google/finish","POST",JsonUtility.ToJson(new Form{code=code,verifier=googleVerifier,guestKey=GuestKey,guestId=RegisteredGuest?PlayerPrefs.GetString(AccountKey+"player-id"):""}),(s,r)=>{
                var reply=JsonUtility.FromJson<Reply>(s);
                if(string.IsNullOrEmpty(reply.token)){googleMessage="Could not open your player session.";return;}
                ClearGoogleAttempt();googleMessage="";
                PlayerPrefs.DeleteKey(AccountKey+"registered-guest");
                privateGoogle=true;PlayerPrefs.SetInt(AccountKey+"google-private",1);
                admission=new Admission{active=true,accountAccess=true};
                RememberChoice();PlayerPrefs.SetInt(AccountKey+"finish-profile",1);
                Grant(s,reply.created,false);OpenRegistration();
                PlayerPrefs.DeleteKey(GuestProgress);PlayerPrefs.Save();
            },status=>{
                if(status!=0 && status!=429 && status<500)ClearGoogleAttempt();else retryGoogleCode=code;
                googleMessage=status==409?"This Google account already has a player. Choose another account to link this guest.":status==422?"Choose a Google account with a verified email address.":status==400?"This sign-in expired. Choose your account again.":status==429?"Please wait a minute before retrying.":"Could not finish sign-in. Your progress is safe.";
            });
        }
        void GoogleScreen(){
            if(Header("GOOGLE SIGN-IN","Connect your Google account to your player profile.",Page.Home)){ClearGoogleAttempt();return;}
            Panel(221,256,1230,541,Slate,26);
            Mid(268,319,1136,84,"YOUR GAME PROFILE",51,White);
            Mid(255,415,1162,106,googleMessage,32,Grey);
            if(!busy && !requestGoogle){
                string saved=retryGoogleCode;
                if(!string.IsNullOrEmpty(saved) && googleVerifier!=""){
                    if(Button(571,558,530,92,"FINISH SIGN-IN",true,32))returnCode=saved;
                }else if(googlePaused){
                    if(Button(571,558,530,92,RegisteredGuest?"BACK TO GAME":"GUEST PROFILE",true,32)){if(RegisteredGuest)Show(Page.Home);else EnterFlow(false);}
                }else if(GoogleButton(571,558,530,92))BeginGoogle();
            }
        }
        void PrivacyPanel(){
            Panel(438,222,1142,666,Slate,26);
            if(confirm=="revoke"){RevokePanel();return;}
            if(confirm=="withdraw"){
                Mid(483,325,1050,85,"STOP ALL SHARING?",51,Gold);
                Mid(472,426,1076,67,"Scores will be hidden. Friend links and invites will be removed.",32,White);
                Mid(472,504,1076,60,"Your local game and cloud save stay available.",31,Grey);
                if(Button(564,655,425,94,"CANCEL",true,35)&&!busy)confirm="";
                if(Button(1014,655,425,94,"STOP SHARING",false,32))WithdrawSharing();
                return;
            }
            if(confirm=="delete"){
                Mid(483,332,1050,85,"DELETE ONLINE ACCOUNT?",54,Coral);
                Mid(483,435,1050,69,"Server progress and friend links will be erased.",36,White);
                Mid(483,508,1050,66,"Local progress on this device stays available.",31,Grey);
                if(Button(564,655,425,94,"KEEP ACCOUNT",true,35) && !busy)confirm="";
                if(Button(1014,655,425,94,"DELETE",false,35) && !busy){
                    confirm="";
                    Call("account","DELETE",null,(s,r)=>Leave());
                }
                return;
            }
            bool verify=admission!=null && admission.accountAccess && !OnlineAllowed;
            Mark(12,1006,302,38,Ice);
            Mid(473,349,1070,77,verify?"ONLINE ACCESS":"PRIVATE PLAY",52,White);
            Mid(477,434,1062,58,verify?"A verified adult account is required. Guest play stays free.":"Play the campaign, earn rewards and race your best.",32,Grey);
            if(origin!=""){
                if(Button(555,529,426,78,verify?"CHECK AGE":"CHECK ACCESS",true,30) && !busy){
                    if(verify)VerifyAge();else CheckAccess();
                }
                bool enter=verify && proofSecret!="";
                if(Button(1002,529,460,78,enter?"ENTER CODE":"PRIVACY & HELP",false,30)){
                    if(enter)Ask("admit","Private verification code");
                    else OpenGamePage(config.publicGame.TrimEnd('/')+"/privacy");
                }
                if(enter)Mid(477,611,1062,52,"Return with your private code within three minutes.",27,Mint);
            }
            if(Button(555,698,426,91,"MY RECORDS",true,33,6)){aim=profile.Mode;Show(Page.Records);}
            if(Joined){
                if(Button(1002,698,460,91,"DELETE ACCOUNT",false,32) && !busy)confirm="delete";
                if(Button(555,802,426,70,"STOP SHARING",false,28) && !busy)confirm="withdraw";
                if(Button(1002,802,460,70,"SIGN OUT OTHERS",false,28) && !busy)confirm="revoke";
            }else if(Button(1002,698,460,91,"VAULTS",false,33))Show(Page.Levels);
        }
        void Events(){
            int day=Ready?me.day:Today,week=HeistProfile.WeekOf(day),season=week/4%3;
            int stamp=profile.LoginChain,streak=Ready && CanEnterEvents?me.streak:stamp;
            Panel(438,222,1142,208,Slate,26);
            Mark(5,515,324,42,Gold);
            Text(592,246,591,72,"DAILY DROP",50,White);
            Text(593,320,610,64,streak+" visits    /    Next drop +"+HeistProfile.VisitPrize(streak+1)+" CR",33,Grey,false,true);
            bool taken=profile.CheckDay>=day;
            if(Button(1200,277,340,94,taken?"COLLECTED":"COLLECT",!taken,37) && !taken && (!Ready || !CanEnterEvents || !busy)){
                if(Ready && CanEnterEvents)Call("checkin","POST","{}",(s,r)=>{
                    me=JsonUtility.FromJson<Account>(s);ClaimDrop(me.day,me.streak);
                });else ClaimDrop(day,0);
            }
            Panel(438,450,1142,436,Slate,26);
            var color=RGB(HeistProfile.Tints[4+season]);
            Text(478,469,690,71,HeistProfile.Festivals[season],51,color);
            Mid(1195,483,342,53,"WEEK "+(week%4+1)+"  /  4",29,Grey);
            bool local=!CanEnterEvents || !Ready, same=week==profile.LocalWeek;
            int progress=!local?me.seasonWins:profile.LocalSeason==week/4?HeistProfile.Bits(profile.LocalDistricts):0;
            Text(478,541,1028,53,profile.OwnStyle(4+season)?HeistProfile.Looks[4+season]+" unlocked. Equip it in Outfits.":
                "Clear 6 different vaults this season for the "+HeistProfile.Looks[4+season]+" outfit.",32,White,false,true);
            for(int i=0;i<6;i++)Box(480+i*177,609,164,11,i<progress?color:Line,5);
            Text(478,643,1080,46,"WEEKLY MISSIONS    /    40 CR EACH    /    DISTINCT VAULTS",27,Ice);
            MissionStat(480,"Escape vaults",!local?me.wins:same?HeistProfile.Bits(profile.LocalWins):0,3);
            MissionStat(820,"Clean escape",!local?me.clean:same?HeistProfile.Bits(profile.LocalClean):0,1);
            MissionStat(1160,"Use an Echo",!local?me.echo:same?HeistProfile.Bits(profile.LocalEchoes):0,2);
            if(Button(478,778,505,78,"OPEN DAILY HEIST",true,32)){
                Show(Page.Daily);
            }
            if(Button(1002,778,533,78,"WEEKLY RELAY",false,32))Show(Page.Contracts);
        }
        void ClaimDrop(int day,int streak){
            int prize=profile.CheckIn(day,streak);if(prize==0)return;
            banner="Daily drop collected    /    +"+prize+" credits";SavePrefs();PlayCue(Prize,.75f,RewardPulse);
        }
        void MissionStat(int x,string label,int value,int goal){
            Text(x,693,271,55,label,31,White,false,true);Mid(x+228,693,94,55,Min(value,goal)+" / "+goal,31,value>=goal?Mint:Grey);
        }
        void Outfits(){
            int i=wardrobe;
            Color c=i==0?Ice:RGB(HeistProfile.Tints[i]);
            Panel(438,222,1142,666,Slate,26);
            Text(481,251,705,68,"SIGNATURE OUTFITS",49,White);
            Mid(1194,253,342,64,profile.Credits+" CREDITS",34,Gold);
            for(int j=0;j<7;j++){
                int x=542+j*154;
                if(i==j)Dot(x,412,68,c);
                Dot(x,412,62,Ink);Mark(8,x,412,38,j==0?Grey:RGB(HeistProfile.Tints[j]));
                if(Hit(x-71,344,142,142)){wardrobe=j;return;}
            }
            Mid(475,506,1064,92,HeistProfile.Looks[i].ToUpperInvariant(),62,c);
            bool own=profile.OwnStyle(i),ready=own||i<3&&profile.Credits>=i*100;
            string rule=i==0?"Use the scarf and armor from your locker.":own?"Unlocked. Your locker accessories stay equipped.":
                i<3?"Permanent outfit    /    "+(100*i)+" credits":i==3?"Complete all 3 weekly missions in one week.":"Escape 6 different vaults during "+HeistProfile.Festivals[i-4]+".";
            Mid(470,608,1075,62,rule,33,Grey);
            if(Button(484,754,375,88,"LOCKER",false,34,8))Show(Page.Collection);
            if(Button(880,754,649,88,profile.Style==i?"EQUIPPED":own?"EQUIP":i>2?"VIEW EVENTS":ready?"BUY & EQUIP":"EARN CREDITS",profile.Style!=i,35)){
                if(ready && profile.Wear(i)){if(!own)PlayCue(Prize,.65f,RewardPulse);Look();SavePrefs();banner="Outfit equipped";}
                else ChangeTab(0);
            }
        }
        void ConnectPanel(){
            Panel(438,222,1142,666,Slate,26);
            Portrait(1004,351,0,65);
            Mid(455,446,1100,83,Joined?"RECONNECT":origin==""?"OFFLINE EDITION":"JOIN THE CREW",58,White);
            Mid(455,534,1100,65,origin==""?"This build has no server. You can still play, earn credits and equip outfits.":Joined?"Your device keeps unfinished uploads until you reconnect.":"Back up progress and verify runs. Sharing is off until you choose it.",31,Grey);
            if(origin==""){
                if(Button(494,656,512,90,reminders?"REMINDERS ON":"DAILY REMINDER",reminders,32))ToggleAlerts();
                if(Button(1026,656,492,90,"RATE GAME",false,32))RateGame();
            }else{
                if((Joined?Button(494,656,512,90,"RETRY",true,30):GoogleButton(494,656,512,90)) && !busy){
                    if(Joined)Sync();else BeginGoogle();
                }
                if(Button(1026,656,492,90,Joined?"PLAY OFFLINE":"GUEST PROFILE",false,35)){if(Joined)Show(Page.Home);else OpenRegistration();}
            }
            if(Button(630,777,750,74,"SHARE ECHO HEIST",false,32))ShareGame(false);
        }
        void Table(){
            bool board=section==1,people=section==2;
            if(people||board&&kind==0){
                if(Button(439,224,221,81,"VAULT  "+filterVault.ToString("00"),false,31)&&!busy){filterVault=filterVault%10+1;ListRows();}
                if(Button(672,224,222,81,Difficulties[filterMode],false,29)&&!busy){filterMode=(filterMode+1)%3;ListRows();}
            }
            if(board){
                if(Button(908,224,207,81,Contests[kind],false,31)&&!busy){kind=(kind+1)%3;ListRows();}
                if(Button(1127,224,214,81,fastest?"FASTEST":"SCORE",false,31)&&!busy){fastest=!fastest;ListRows();}
                if(Button(1353,224,226,81,friendsOnly?"FRIENDS":"GLOBAL",friendsOnly,31)&&!busy){friendsOnly=!friendsOnly;ListRows();}
                if(kind>0)Text(444,227,451,76,kind==1?"VAULT "+me.daily+"    /    NORMAL":"ALL THREE LEGS",35,Ice);
            }else if(people){
                if(Button(906,224,322,81,"ADD BY ID",true,31)&&!busy)Ask("friend","Friend ID");
                if(Button(1240,224,339,81,"INVITE",false,31))ShareGame(true);
            }else{
                Text(445,220,800,87,"GHOST CHALLENGES",46,White);
                if(Button(1220,224,359,81,"REFRESH",false,31)&&!busy)ListRows();
            }
            for(int n=0;n<4 && n+offset<rows.Length;n++){
                Row row=rows[n+offset];int y=331+n*111;
                Panel(438,y,1142,99,row.id==me.id?Line:Slate,21);
                Portrait(506,y+50,row.avatar,34);
                Text(565,y+1,300,54,(board?(n+offset+1).ToString("00")+"   ":"")+row.name,34,White);
                Text(566,y+49,304,41,people?row.id:board?row.id==me.id?"YOUR BEST":"VERIFIED":"VAULT "+row.level+"   /   "+Difficulties[row.mode],24,Grey);
                if(row.id!=me.id){
                    Mark(17,890,y+48,20,Ice);
                    if(Hit(452,y,480,99) && !busy){subject=row;safety=SafetyView.Person;return;}
                }
                if(people){
                    if(row.status=="sent")Mid(945,y,324,99,"INVITED",31,Grey);
                    else if(Button(942,y+14,330,71,row.status=="invite"?"ACCEPT":"CHALLENGE",true,29)&&!busy)Social(row.status=="invite"?"accept":"send",row.id);
                    if(Button(1291,y+14,260,71,row.status=="invite"?"DECLINE":"REMOVE",false,29)&&!busy)Social("remove",row.id);
                }else{
                    Mid(954,y,225,99,row.points+" PTS",33,Gold);
                    Mid(1174,y,192,99,(row.ms*.001f).ToString("F2")+" s",29,Grey);
                    if((!board||kind==0)&&Button(1374,y+14,181,71,"RACE",true,29)&&!busy)RaceFriend(row,!board);
                }
            }
            if(rows.Length==0){
                Panel(438,330,1142,432,Slate,25);Mark(people?18:6,1006,459,52,Mint);
                Mid(451,541,1112,73,busy?"LOADING":people?"BUILD YOUR CREW":board?"NO FINISHES YET":"NO CHALLENGES YET",46,White);
                Mid(450,615,1114,61,people?"Share your ID, then accept a friend request.":board?"Finish a ranked run without jump assist.":"Ask a friend to send a verified run. Invites last 7 days.",31,Grey);
            }
            if(offset>0 && Button(440,794,212,79,"PREV",false,30))offset-=4;
            Mid(661,794,672,79,rows.Length>0?"Tap a player to report or block    /    "+(1+offset/4)+" OF "+Max(1,(rows.Length+3)/4):"",28,Grey);
            if(offset+4<rows.Length&&Button(1360,794,218,79,"NEXT",false,30))offset+=4;
        }
        static string SaveSummary(HeistProfile p)=>p.Total+" STARS    /    "+p.Credits+" CR    /    "+p.Clears+" CLEARS";
        void AccountPanel(){
            if(!Ready){ConnectPanel();return;}
            Panel(438,222,1142,666,Slate,26);
            if(confirm!=""){
                string msg=confirm=="delete"?"Delete this account and all server progress?":confirm=="load"?"Replace local progress with the cloud save?":"Replace the cloud save with this device's progress?";
                Mid(456,358,1100,86,msg,40,White);Mid(456,466,1100,63,"This action cannot be undone.",32,Gold);
                if(Button(496,649,488,90,"CANCEL"))confirm="";
                if(Button(1008,649,513,90,"CONFIRM",true)&&!busy){
                    var action=confirm;confirm="";
                    if(action=="delete")Call("account","DELETE",null,(s,r)=>Leave());
                    else if(action=="load")Download();else Upload();
                }
                return;
            }
            if(secret!=""){
                Mid(470,300,1080,86,"KEEP THIS CODE PRIVATE",43,Gold);
                Mid(452,443,1111,91,secret,42,White);
                Mid(454,568,1109,69,secret.Length>16?"Single use within a year. Recovery signs out other devices.":"Enter on your other device within 10 minutes.",30,Grey);
                if(Button(716,737,582,91,"DONE",true))secret="";return;
            }
            Portrait(530,316,me.avatar,54);
            if(!privateGoogle && Hit(465,250,130,130)&&!busy)EditName(me.name,(me.avatar+1)%6);
            Text(619,251,478,72,me.name,45,White);Text(621,323,475,51,me.id,28,Ice);
            if(!privateGoogle && Button(1090,266,203,83,"RENAME",false,29)&&!busy)Ask("name","Name (3-16 letters or digits)");
            if(Button(1306,266,228,83,"PRIVACY",true,29)){
                if(privateGoogle)OpenGamePage(config.publicGame.TrimEnd('/')+"/privacy");else OpenPrivacy();
            }
            if(clash){
                Mid(457,378,1103,71,"CHOOSE YOUR SAVE",43,Gold);
                Mid(480,461,511,54,"THIS DEVICE",30,Ice);
                Mid(1008,461,523,54,"CLOUD    /    REV "+shownRev,30,Ice);
                Mid(480,523,511,55,SaveSummary(profile),29,White);
                Mid(1008,523,523,55,cloudPreview!=null?SaveSummary(cloudPreview):shownRev==0?"NO BACKUP":busy?"LOADING":"RETRY TO REVIEW",29,White);
                Mid(492,747,1047,67,"Device controls and the active checkpoint stay on this phone.",30,Grey);
                if(Button(480,624,511,91,"KEEP DEVICE") && !busy && (shownRev==0 || cloudPreview!=null))confirm="push";
                if(shownRev!=0 && Button(1008,624,523,91,cloudPreview==null?"RETRY":"USE CLOUD") && !busy){
                    if(cloudPreview==null)Conflict();else confirm="load";
                }
                return;
            }
            if(privateGoogle){
                Mid(458,427,1105,75,RegisteredGuest?"GUEST PROFILE":"GOOGLE ACCOUNT",46,White);
                Mid(460,509,1100,66,dirty?"Changes on this device are waiting to sync.":"Your progress is backed up.",32,Grey);
                if(Button(479,660,338,89,"SYNC NOW",true,32)&&!busy){if(dirty)Upload();else Sync();}
                if(RegisteredGuest){if(GoogleButton(834,660,338,89) && !busy)EnterFlow(true);}
                else if(Button(834,660,338,89,"SIGN OUT",false,30)&&!busy)Call("google/session","DELETE",null,(s,r)=>{Leave();Show(Page.Home);});
                if(Button(1189,660,338,89,"DELETE ACCOUNT",false,29)&&!busy)confirm="delete";
                return;
            }
            if(signIn){
                if(signInLink!=""){
                    bool google=signInLink.StartsWith(origin+"/signin/Google?",StringComparison.Ordinal);
                    if(google?GoogleButton(609,411,787,86):Button(609,411,787,86,"OPEN SECURE SIGN-IN",true,32))OpenGamePage(signInLink);
                }else Mid(452,406,1114,70,"RETURN WITH YOUR ONE-TIME CODE",40,Mint);
                if(Button(477,521,510,84,"LINK ACCOUNT"))Ask("link","Provider code");
                if(Button(1004,521,531,84,"RESTORE ACCOUNT"))Ask("restore","Provider code");
                if(Button(740,700,531,84,"CANCEL"))signIn=false;
                return;
            }
            if(Button(473,397,340,77,"DEVICE CODE",false,30))MakeCode(false);
            if(Button(832,397,341,77,"RECOVERY KEY",false,30))MakeCode(true);
            if(Button(1191,397,348,77,"USE A CODE",false,30))Ask("recover","Device or recovery code");
            if(Button(473,494,340,77,"SYNC NOW",true,30)&&!busy){if(dirty)Upload();else Sync();}
            if(Button(832,494,341,77,"RESTORE",false,30)&&!busy)confirm="load";
            if(Button(1191,494,348,77,"DELETE ACCOUNT",false,29)&&!busy)confirm="delete";
            if(Button(473,591,340,77,reminders?"ALERTS   /   ON":"ALERTS   /   OFF",reminders,29))ToggleAlerts();
            if(Button(832,591,341,77,"SHARE STATS",false,30))ShareGame(false);
            if(Button(1191,591,348,77,"RATE GAME",false,30))RateGame();
            if(me.google && !me.googleLinked && GoogleButton(473,692,340,76))Provider("Google");
            if(me.apple && Button(832,692,341,76,me.appleLinked?"APPLE LINKED":"APPLE",false,28))Provider("Apple");
            if(me.email && Button(1191,692,348,76,me.emailLinked?"EMAIL LINKED":"EMAIL CODE",false,28))Ask("email","Your email address");
            if(!me.google&&!me.apple&&!me.email)Mid(455,692,1100,76,"Device codes link phones. Privacy controls who sees your runs.",29,Grey);
            Mid(456,788,1104,70,(dirty?"BACKUP PENDING":"SYNCED")+"    /    "+mail.items.Count+" RUNS QUEUED    /    "+(IsLocal?"LOCAL SERVER":"ONLINE"),27,Mint);
        }
        void MakeCode(bool recovery){
            if(!busy)Call("code","POST",JsonUtility.ToJson(new Form{code=recovery?"recovery":"device"}),(s,r)=>{if(section==5)secret=JsonUtility.FromJson<Reply>(s).code;});
        }
        void EditName(string name,int avatar){
            Call("profile","PUT",JsonUtility.ToJson(new Form{name=name,avatar=avatar}),(s,r)=>{me=JsonUtility.FromJson<Account>(s);banner="Profile updated";});
        }
        void Provider(string provider){
            Call("auth/start","POST",JsonUtility.ToJson(new Form{name=provider}),(s,r)=>{
                signInLink=origin+"/signin/"+provider+"?start="+JsonUtility.FromJson<Reply>(s).code;signIn=true;
            });
        }
        void Entered(string action,string value){
            value=value.Trim();if(value==""||busy)return;
            if(action=="admit" && proofSecret!=""){
                bool returning=Joined;
                Call("access/activate","POST",JsonUtility.ToJson(new Form{code=value.ToUpperInvariant(),verifier=proofSecret}),(s,r)=>{
                    admission=JsonUtility.FromJson<Admission>(s);
                    proofSecret=proofLink="";InitDevice();
                    if(!returning){Grant(s,true);return;}
                    // Re-verifying this device must preserve unsent scores and the local save revision.
                    privateGoogle=false;PlayerPrefs.DeleteKey(AccountKey+"google-private");
                    token=JsonUtility.FromJson<Reply>(s).token;WriteAccess(AccountKey+"session",token);
                    PlayerPrefs.Save();Sync();
                },status=>banner="Check your private code or try a new age check.");
            }else if(action=="email"){
                Call("email","POST",JsonUtility.ToJson(new Form{email=value}),(s,r)=>{
                    signIn=true;signInLink="";banner="Check your email. Your code expires in ten minutes.";
                });
            }else if(action=="friend")Social("request",value);
            else if(action=="name"&&Ready)EditName(value,me.avatar);
            else{
                signIn=false;
                Call(action=="recover"?"redeem":"provider","POST",JsonUtility.ToJson(new Form{code=value.ToUpperInvariant(),restore=action=="restore"}),(s,r)=>Grant(s,false));
            }
        }
    }
}
