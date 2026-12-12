using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

namespace EchoHeist
{
    // The same client runs on native and WebGL. A missing server never blocks offline play.
    public sealed partial class RunnerView
    {
        [Serializable] sealed class LinkConfig {
            public string origin="",pushAppId="",storeIOS="",storeAndroid="",publicGame="https://echoheist.cxsource.tech/";
            public string[] gameCenter,playGames;
        }
        [Serializable] sealed class Account {
            public string id,name;
            public int avatar,day,week,season,daily,revision,lastLogin,streak,wins,clean,echo,seasonWins;
            public bool google,apple,email,googleLinked,appleLinked,emailLinked;
            public Sharing privacy;
        }
        [Serializable] sealed class Row {
            public string id,name,status;
            public int avatar,points,ms,mode,level;
        }
        [Serializable] sealed class Reply {public string token,id,code,tape,verifier;public Row[] rows;public bool more,created;public int flowVersion;}
        [Serializable] sealed class Form {
            public string name,id,action,code,verifier,email,guestKey,guestId;
            public int avatar,level,mode;
            public bool restore;
        }
        [Serializable] sealed class RunPacket {
            public string tape,kind;
            public int level,mode,day,leg,version=HeistRules.Version;
        }
        [Serializable] sealed class Mail {public List<RunPacket> items=new List<RunPacket>();}
        const string LinkKey="echo.crew.1.";
        const string GuestProgress="echo.device.guest-edits.1";
        string googleVerifier="",googleStart="",googleMessage="";
        bool privateGoogle;
        LinkConfig config=new LinkConfig();
        string origin="",token="",banner="",secret="",confirm="";
        int revision,changes,shownRev;
        float nextSync,refreshAt;
        bool dirty,busy,connected,clash,refresh,signIn;
        Mail mail=new Mail();
        Account me;
        Row[] rows=Array.Empty<Row>();
        int section,offset,filterVault=1,filterMode=1,kind,wardrobe;
        bool friendsOnly,fastest;
        const string ProductionGame="https://echoheist.cxsource.tech";
        const string ProductionApi="https://apiechoheist.cxsource.tech";
        // Native keychain and preference keys already include the original origin.
        // Keep existing sessions, save revisions and queued recordings in place.
        const string PreviousAccountScope="https://play.cxsource.tech";
        string AccountKey=>LinkKey+(origin==ProductionApi?PreviousAccountScope:origin)+".";
        bool Joined=>!string.IsNullOrEmpty(token);
        bool Ready=>connected && me!=null;
        // No account, advertising or social traffic until a reviewed eligibility service
        // can attest the audience and market. Loopback is for isolated integration tests.
        bool IsLocal {get;set;}
        [Serializable] sealed class Admission {
            public bool accountAccess,active,socialAccess,eventAccess,competitionReview;
            public int minimumAge;
        }
        Admission admission;
        string proofSecret="",proofLink="",signInLink="";
        bool OnlineAllowed=>IsLocal || admission!=null && admission.active && Joined;
        bool CanShare=>!privateGoogle && (IsLocal || OnlineAllowed && admission.socialAccess);
        bool CanEnterEvents=>!privateGoogle && (IsLocal || OnlineAllowed && admission.eventAccess);
        void CheckAccess(){
            if(IsLocal || origin=="" || busy)return;
            Call("access/status","GET",null,(s,r)=>{
                admission=JsonUtility.FromJson<Admission>(s);
                if(OnlineAllowed){InitDevice();Sync();}
                else{connected=false;me=null;banner=admission.accountAccess?"Verify eligibility to connect.":"Guest play available. Online access is paused.";}
            });
        }
        static string Hex(byte[] b)=>BitConverter.ToString(b).Replace("-","");
        void VerifyAge(){
            if(proofSecret==""){
#if UNITY_WEBGL && !UNITY_EDITOR
                proofSecret=EchoDeviceSecret();
#else
                var bytes=new byte[32];
                using(var rng=System.Security.Cryptography.RandomNumberGenerator.Create())rng.GetBytes(bytes);
                proofSecret=Hex(bytes);
#endif
                if(string.IsNullOrEmpty(proofSecret)){proofSecret="";banner="Secure access unavailable. You can keep playing offline.";return;}
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    proofLink=origin+"/access?device="+Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(proofSecret)));
            }
            OpenGamePage(proofLink);
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string EchoServer();
        [DllImport("__Internal")] static extern string EchoDeviceSecret();
#endif
        void InitClub(){
            var file=Resources.Load<TextAsset>("EchoNetwork");
            if(file)JsonUtility.FromJsonOverwrite(file.text,config);
#if ECHO_HOSTED && !UNITY_WEBGL
            config.origin=ProductionApi;
            config.publicGame=ProductionGame+"/";
#endif
            origin=(config.origin??"").TrimEnd('/');
#if UNITY_WEBGL && !UNITY_EDITOR
            string here=EchoServer();
            if(!string.IsNullOrEmpty(here)){
                origin=here==ProductionGame?ProductionApi:here;
                if(Uri.TryCreate(here,UriKind.Absolute,out var site) && (site.Scheme=="https" || site.IsLoopback))config.publicGame=site.GetLeftPart(UriPartial.Authority)+"/";
            }
#endif
            if(!Uri.TryCreate(origin,UriKind.Absolute,out var addr) || addr.Scheme!="https" && !(addr.Scheme=="http" && addr.IsLoopback))origin="";
            // The origin is fixed at startup. Avoid allocating a URI per frame.
            IsLocal=origin!="" && addr.IsLoopback;
            token=origin==""?"":ReadAccess(AccountKey+"session");
            privateGoogle=Joined && PlayerPrefs.GetInt(AccountKey+"google-private")==1;
            if(origin!="" && !GooglePlayer){
                var pending=(ReadAccess(AccountKey+"pending-google")??"").Split('.');
                if(pending.Length==3 && long.TryParse(pending[0],out var expires) && expires>DateTimeOffset.UtcNow.ToUnixTimeSeconds() &&
                    pending[1].Length==64 && pending[2].Length==64){googleStart=pending[1];googleVerifier=pending[2];returnCode=ReadAccess(AccountKey+"google-return")??"";}
            }
            revision=PlayerPrefs.GetInt(AccountKey+"revision");
            dirty=(Joined || RegisteredGuest) && PlayerPrefs.GetInt(AccountKey+"dirty")!=0;
            try{JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(AccountKey+"mail","{}"),mail);}catch(ArgumentException){}
            if(mail.items==null)mail=new Mail();
            lastStyles=profile.Styles;nextSync=Time.unscaledTime+2;refresh=Joined;
            if(OnlineAllowed && Joined)InitDevice();else if(Joined)CheckAccess();
        }
        void DirtyClub(){
            if(!Joined && !RegisteredGuest)return;
            dirty=true;changes++;nextSync=Time.unscaledTime+1;
            PlayerPrefs.SetInt(AccountKey+"dirty",1);
        }
        void SaveMail(){PlayerPrefs.SetString(AccountKey+"mail",JsonUtility.ToJson(mail));PlayerPrefs.Save();}
        void ReportRace(string data){
            if(privateGoogle || !OnlineAllowed || !Joined || data.Length==0 || !CanEnterEvents && (game.Daily || game.Weekly))return;
            var f=new RunPacket{level=game.Level,mode=game.Mode,kind=game.Daily?"daily":game.Weekly?"relay":"campaign",day=game.Day,leg=game.Leg,tape=data};
            while(mail.items.Count>0 && (mail.items.Count>=16 || JsonUtility.ToJson(mail).Length+data.Length>260000))mail.items.RemoveAt(0);
            mail.items.Add(f);SaveMail();nextSync=0;
        }
        void ClubTick(){

#if UNITY_WEBGL && !UNITY_EDITOR
            if(entryAction!=null)return;
#endif
            if(!Joined && RegisteredGuest && GuestKey!="" && !busy && page==Page.Home && Time.unscaledTime>=nextSync){
                nextSync=Time.unscaledTime+60;
                Call("registration/guest","POST",JsonUtility.ToJson(new Registration{guestKey=GuestKey}),(reply,r)=>{GrantGuest(reply);CheckAccess();});
                return;
            }
            if(!OnlineAllowed)return;
            if(!Joined || busy || Time.unscaledTime<nextSync || page!=Page.Home && page!=Page.Club)return;
            if(refresh || Time.unscaledTime>refreshAt){if(safety==SafetyView.Closed && confirm=="")Sync();return;}
            if(!Ready)return;
            if(mail.items.Count>0){
                var run=mail.items[0];
                if(!CanEnterEvents && run.kind!="campaign"){mail.items.RemoveAt(0);SaveMail();return;}
                Call("race","POST",JsonUtility.ToJson(run),(s,r)=>{
                    mail.items.RemoveAt(0);SaveMail();banner="Finish verified";refresh=mail.items.Count==0;
                },status=>{if(status==400 || status==413){mail.items.RemoveAt(0);SaveMail();banner="Expired or invalid run skipped";}else nextSync=Time.unscaledTime+60;});
            }else if(dirty && !clash)Upload();
        }
        void Sync(){
            if(!OnlineAllowed || !Joined || busy)return;
            refresh=false;refreshAt=Time.unscaledTime+75;
            Call("me","GET",null,(s,r)=>{
                me=JsonUtility.FromJson<Account>(s);connected=true;
                if(me.revision!=revision){
                    if(dirty || me.revision==0 || page!=Page.Home && page!=Page.Club){Conflict();return;}
                    Download();return;
                }
                // An offline daily drop is posted once on reconnect. Never grant the credits twice.
                if(CanEnterEvents && profile.CheckDay==me.day && me.lastLogin<me.day){
                    Call("checkin","POST","{}",(reply,etag)=>{me=JsonUtility.FromJson<Account>(reply);refresh=true;});
                    return;
                }
                int eventWeek=profile.EventWeek;
                if(CanEnterEvents && (profile.EventRewards(me.week,me.wins,me.clean,me.echo,me.seasonWins)>0 || profile.Styles!=lastStyles || eventWeek!=profile.EventWeek)){
                    lastStyles=profile.Styles;SavePrefs();
                }
                if(CanShare && page==Page.Club && section>=1 && section<=3)ListRows();
            });
        }
        int lastStyles;
        HeistProfile cloudPreview;
        void Conflict(){
            clash=true;shownRev=me.revision;cloudPreview=null;
            banner="Two saves found. Choose one in Account.";
            if(busy || shownRev==0)return;
            Call("save","GET",null,(s,rev)=>{
                if(!clash || rev<=0)return;
                var copy=new HeistProfile();
                JsonUtility.FromJsonOverwrite(s,copy);
                if(!copy.Valid){banner="Cloud copy needs review. Device progress kept.";return;}
                string remote=JsonUtility.ToJson(copy);
                bool matchesDevice=remote==JsonUtility.ToJson(profile);
                if(matchesDevice || UploadReceipt(rev,remote)==PlayerPrefs.GetString(AccountKey+"upload-receipt")){
                    Ack(rev,matchesDevice);nextSync=Time.unscaledTime;return;
                }
                cloudPreview=copy;shownRev=rev;
            });
        }
        static string UploadReceipt(int expectedRevision,string snapshot){
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return expectedRevision+"."+Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(snapshot)));
        }
        void Ack(int rev,bool clear){
            PlayerPrefs.DeleteKey(AccountKey+"upload-receipt");
            revision=rev;me.revision=rev;
            PlayerPrefs.SetInt(AccountKey+"revision",rev);
            if(clear){dirty=false;PlayerPrefs.SetInt(AccountKey+"dirty",0);}
            PlayerPrefs.Save();clash=false;cloudPreview=null;
        }
        void Upload(){
            int change=changes;
            string snapshot=JsonUtility.ToJson(profile);
            PlayerPrefs.SetString(AccountKey+"upload-receipt",UploadReceipt((clash?shownRev:revision)+1,snapshot));
            PlayerPrefs.Save();
            Call("save","PUT",snapshot,(s,rev)=>{
                Ack(rev>0?rev:revision+1,changes==change);if(banner==""||banner=="Progress backed up")banner="Progress backed up";
            },status=>{if(status==409){refresh=true;banner="Newer save found. Checking progress...";}
                else if(status==400||status==413||status==428){clash=true;shownRev=me.revision;banner="Backup declined. Local progress retained.";}});
        }
        void Download(){
            int change=changes;
            Call("save","GET",null,(s,r)=>{
                if(changes!=change || (page!=Page.Home && page!=Page.Club) || (clash && r!=shownRev)){
                    if(r>0)me.revision=r;
                    confirm="";Conflict();return;
                }
                var p=new HeistProfile();JsonUtility.FromJsonOverwrite(s,p);
                if(!p.Valid){banner="Save could not be restored";return;}
                p.InitTouch();p.NewSeason();
                // Keep the physical layout, device preferences, and in-progress checkpoint local.
                p.Touch=profile.Touch;p.Fixed=profile.Fixed;p.Large=profile.Large;p.Mirror=profile.Mirror;
                p.Saver=profile.Saver;p.Audio=profile.Audio;p.Buzz=profile.Buzz;p.Reduced=profile.Reduced;
                p.Wide=profile.Wide;p.Shake=profile.Shake;p.Assist=profile.Assist;p.Race=profile.Race;
                p.Opacity=profile.Opacity;p.Sensitivity=profile.Sensitivity;p.Reach=profile.Reach;
                profile=p;Look();
                PlayerPrefs.SetString(Preferences,JsonUtility.ToJson(profile));Ack(r>0?r:me.revision,true);
                banner="Cloud progress restored";refresh=true;
            });
        }
        void Grant(string json,bool fresh,bool syncNow=true){
            var result=JsonUtility.FromJson<Reply>(json);
            if(string.IsNullOrEmpty(result.token))return;
            bool same=me!=null && me.id==result.id || PlayerPrefs.GetString(AccountKey+"player-id")==result.id;
            PlayerPrefs.SetString(AccountKey+"player-id",result.id);
            token=result.token;WriteAccess(AccountKey+"session",token);
            if(!same){
                PlayerPrefs.DeleteKey(AccountKey+"upload-receipt");
                ClearSafety();cloudPreview=null;secret=confirm="";rows=Array.Empty<Row>();section=5;
                revision=0;PlayerPrefs.SetInt(AccountKey+"revision",0);
                // Never submit a previous account's queued recordings as a new guest.
                mail=new Mail();SaveMail();
                me=null;connected=false;clash=false;
                dirty=fresh||PlayerPrefs.GetInt(GuestProgress)!=0||HasSave||profile.Clears>0||profile.CheckDay>=0||profile.Credits>0||profile.Trained||profile.Total>0||profile.Medals!=0;
                PlayerPrefs.SetInt(AccountKey+"dirty",dirty?1:0);
            }
            PlayerPrefs.Save();banner=fresh?"Guest profile created":"Account linked";
            if(syncNow)Sync();else refresh=true;
        }
        void Leave(){
            ClearSafety();cloudPreview=null;
            WriteAccess(AccountKey+"session","");token="";me=null;privateGoogle=false;PlayerPrefs.DeleteKey(AccountKey+"registered-guest");PlayerPrefs.DeleteKey(AccountKey+"player-id");WriteAccess(AccountKey+"guest-profile","");
            PlayerPrefs.DeleteKey(AccountKey+"google-private");
            connected=dirty=clash=refresh=false;secret=confirm="";rows=Array.Empty<Row>();
            mail=new Mail();SaveMail();banner="Account removed. Local progress is safe.";section=0;
        }
        void Call(string path,string method,string body,Action<string,int> done,Action<long> fail=null){
            if(busy||string.IsNullOrEmpty(origin))return;
            if(!CanPlay)return;
            if(!OnlineAllowed && !path.StartsWith("registration/",StringComparison.Ordinal) && path!="google/start" && path!="google/finish" && path!="access/status" && path!="access/activate" && !(Joined && (path=="account" || path=="privacy" || path=="sessions/others") && method=="DELETE"))return;
            busy=true;StartCoroutine(Request(path,method,body,done,fail));
        }
        IEnumerator Request(string path,string method,string body,Action<string,int> done,Action<long> fail){
            using(var req=new UnityWebRequest(origin+"/api/"+path,method)){
                req.downloadHandler=new DownloadHandlerBuffer();req.timeout=12;req.redirectLimit=0;
                if(body!=null){
                    req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    req.SetRequestHeader("Content-Type","application/json");
                }
                if(Joined && path!="redeem" && path!="guest")req.SetRequestHeader("Authorization","Bearer "+token);
                if(path=="save"&&method=="PUT")req.SetRequestHeader("If-Match","\""+(clash?shownRev:revision)+"\"");
                yield return req.SendWebRequest();
                busy=false;
                long status=req.responseCode;
                if(req.result!=UnityWebRequest.Result.Success){
                    if(status==429){
                        refresh=true;nextSync=Time.unscaledTime+60;
                        banner="Please wait a minute before trying again.";
                    }else if(status==0 || status>=500){
                        connected=false;refresh=true;nextSync=Time.unscaledTime+30;
                        banner="Offline. Saved on this device.";
                    }else if(status==401 && Joined && path!="google/start" && path!="google/finish"){
                        token="";WriteAccess(AccountKey+"session","");connected=false;me=null;
                        ClearSafety();cloudPreview=null;confirm=secret="";rows=Array.Empty<Row>();
                        banner="Session expired. Use your recovery code.";
                    }else if(status==403){
                        string response=req.downloadHandler.text;
                        if(!IsLocal && (response.Contains("verification_required") || response.Contains("private_play"))){
                            admission=null;connected=false;me=null;rows=Array.Empty<Row>();ClearSafety();
                            banner="Online access paused. Progress stays on this device.";fail?.Invoke(status);yield break;
                        }
                        banner=path=="race" || path=="save"?"Sync is restricted. Progress kept on this device.":"Sharing unavailable. Check both players' settings.";
                        nextSync=Time.unscaledTime+60;
                    }else banner=status==404?"No matching run or save":status==409?"Already linked or pending":"Check the details and try again";
                    fail?.Invoke(status);yield break;
                }
                int.TryParse((req.GetResponseHeader("ETag")??"").Trim('"'),out int rev);
                try{done(req.downloadHandler.text,rev);}catch(ArgumentException){banner="Invalid response. Your local game is safe.";}
            }
        }
        void ListRows(){
            if(!CanShare || !Ready || busy || safety!=SafetyView.Closed || ((section==2 || section==3) && !FriendsEnabled))return;
            int selected=section;
            string path=section==2?"friends":section==3?"challenges":
                "board?details=true&kind="+new[]{"campaign","daily","weekly"}[kind]+"&level="+(kind==1?me.daily:filterVault)+"&mode="+(kind==0?filterMode:1)+"&sort="+(fastest?"time":"points")+"&crew="+(friendsOnly?"true":"false");
            Call(path,"GET",null,(s,r)=>{
                if(section!=selected || page!=Page.Club || safety!=SafetyView.Closed)return;
                rows=JsonUtility.FromJson<Reply>(s).rows??Array.Empty<Row>();offset=0;
            });
        }
        void Social(string action,string id){
            if(!Ready)return;
            var f=new Form{action=action,id=id.Trim().ToUpperInvariant(),level=filterVault,mode=filterMode};
            Call(action=="send"?"challenge":"friend","POST",JsonUtility.ToJson(f),(s,r)=>{
                banner=action=="send"?"Challenge sent":action=="request"?"Invite sent":"Crew updated";ListRows();
            });
        }
        void RaceFriend(Row row,bool invite){
            if(row.id!=me.id && !FriendsEnabled){banner="Enable friends in Account privacy to race a friend.";return;}
            int vault=invite?row.level:filterVault,mode=invite?row.mode:filterMode;
            if(vault>profile.Unlocked){banner="Unlock this vault first";return;}
            Call("ghost/"+row.id+"?level="+vault+"&mode="+mode+"&sort="+(fastest?"time":"points")+"&invite="+(invite?"true":"false"),"GET",null,(s,r)=>{
                if(page!=Page.Club)return;
                var tape=JsonUtility.FromJson<Reply>(s).tape;
                if(HeistRules.Decode(tape,race)==0)return;
                guestTape=tape;profile.Mode=mode;Select(vault);
            });
        }
    }
}
