using System;

using System.Text.RegularExpressions;
using UnityEngine;
using static UnityEngine.Mathf;

namespace EchoHeist {
    public sealed partial class RunnerView {
        const string ChoiceKey="echo.device.onboarded.1";
        string ageText="",entryHint="";
        int enteredAge=-1;
        Texture2D googleButton;
        [Serializable] sealed class Registration {
            public string fullName="",username="",email="",guestKey="";
            public int age;
            public bool available;
            public bool open,google,complete,emailVerified;
        }
        Registration details=new Registration();
        bool profileLookup,canRegister,checkingProfile,googlePaused,googleEntry,nameFromGoogle,checkingHandle,saveAfterCheck;
        string handleToCheck="",handleFeedback="";
        const string ExactAge="echo.device.declared-age.1";
        bool RegisteredGuest=>PlayerPrefs.GetInt(AccountKey+"registered-guest")==1;
        bool GooglePlayer=>Joined && !RegisteredGuest;
        bool FinishingProfile=>GooglePlayer && PlayerPrefs.GetInt(AccountKey+"finish-profile")==1;
        void EnterFlow(bool google){
            googleEntry=google;
            if(enteredAge<13){ageText=entryHint="";Show(Page.Age);return;}
            if(google)BeginGoogle();else OpenRegistration();
        }
        string GuestKey=>ReadAccess(AccountKey+"guest-profile");
        bool NeedChoice=>!Joined && PlayerPrefs.GetInt(ChoiceKey)==0;
        void RememberChoice(){
            PlayerPrefs.SetInt(ChoiceKey,1);PlayerPrefs.Save();
        }
        bool GoogleButton(float x,float y,float w,float h){
            if(!googleButton)googleButton=Decode(Resources.Load<TextAsset>(Application.platform==RuntimePlatform.IPhonePlayer?"GoogleButtonIos":"GoogleButton"));
            if(!googleButton)return false;
            GUI.DrawTexture(new Rect(x,y,w,h),googleButton,ScaleMode.ScaleToFit,true);
            return Hit(x,y,w,h);
        }
        void InputField(float x,float y,float w,string label,string value,string placeholder,string action,bool editable=true){
            Text(x,y,w,39,label,28,Mint);
            Panel(x,y+42,w,72,Ink,15);
            Text(x+22,y+42,w-48,72,string.IsNullOrEmpty(value)?placeholder:value,33,string.IsNullOrEmpty(value)?Grey:White);
            if(editable && Hit(x,y,w,116) && !busy)Ask(action,label,value);
        }
        void AgeScreen(){
            Panel(268,136,1136,662,Slate,30);
            Mark(17,379,229,38,Mint);Text(447,177,812,96,"PLAYER ACCESS",36,Mint);
            if(ageBand==AgeBand.Under13){
                Mid(312,336,1048,95,"THIS HEIST IS FOR AGES 13+",58,White);
                Mid(312,460,1048,76,"You cannot start a game on this profile.",33,Grey);return;
            }
            Text(365,282,942,100,"How old are you?",68,White);
            InputField(371,417,930,"Age in years",ageText,"Enter your age","age");
            Text(371,543,940,66,entryHint==""?"Your age determines eligibility and is saved with your player profile.":entryHint,30,entryHint==""?Grey:Gold);
            if(Button(371,650,930,88,"CONTINUE",true)){
                if(!Regex.IsMatch(ageText,"^[0-9]{1,3}$") || !int.TryParse(ageText,out enteredAge) || enteredAge>120){
                    entryHint="Enter a whole number from 0 to 120.";return;
                }
                ageBand=enteredAge<13?AgeBand.Under13:enteredAge<18?AgeBand.Teen:AgeBand.Adult;
                bool first=PlayerPrefs.GetInt(AgeKey)==0;
                if(enteredAge>=13)PlayerPrefs.SetInt(ExactAge,enteredAge);
                PlayerPrefs.SetInt(AgeKey,(int)ageBand);PlayerPrefs.Save();ageText=entryHint="";
                if(CanPlay){if(first){InitEligiblePlayer();Show(Page.Welcome);}else EnterFlow(googleEntry);}
            }
        }
        void Welcome(){
            Panel(254,173,1164,595,Slate,32);
            Mark(13,382,296,42,Gold);Text(450,243,840,100,"ECHO HEIST",42,Mint);
            Mid(286,352,1100,100,"Choose how to play",66,White);
            Mid(308,470,1056,68,"Keep your solo progress with a guest profile or sign in with Google.",34,Grey);
            if(Button(317,607,504,92,"PLAY AS A GUEST",true,37,3))EnterFlow(false);
            if(GoogleButton(861,607,488,92))EnterFlow(true);
        }
        void OpenRegistration(){
            details=new Registration();entryHint=handleFeedback=handleToCheck="";profileLookup=true;
            checkingProfile=true;canRegister=nameFromGoogle=checkingHandle=saveAfterCheck=false;
            Show(Page.Registration);
        }
        void FetchRegistration(){
            if(busy || page!=Page.Registration)return;
            if(!profileLookup){
                if(saveAfterCheck && canRegister){saveAfterCheck=false;Register();return;}
                if(canRegister && handleToCheck!=""){
                    string handle=handleToCheck;handleToCheck="";checkingHandle=true;
                    Call("registration/available","POST",JsonUtility.ToJson(new Registration{username=handle,guestKey=GuestKey}),(s,r)=>{
                        checkingHandle=false;
                        if(page==Page.Registration && details.username==handle)handleFeedback=JsonUtility.FromJson<Registration>(s).available?"Username available.":"That username is taken.";
                    },status=>{checkingHandle=false;if(details.username==handle)handleFeedback="Availability will be checked when you save.";});
                }
                return;
            }
            profileLookup=false;
            if(origin==""){RegistrationPaused(0);return;}
            Call("registration/status","GET",null,(s,r)=>{
                if(page!=Page.Registration)return;
                if(!JsonUtility.FromJson<Registration>(s).open){RegistrationPaused(403);return;}
                if(!GooglePlayer && GuestKey==""){canRegister=true;checkingProfile=false;return;}
                Call("registration/lookup","POST",JsonUtility.ToJson(new Registration{guestKey=GuestKey}),(reply,v)=>{
                    if(page!=Page.Registration)return;
                    var record=JsonUtility.FromJson<Registration>(reply);
                    if(record.complete && GooglePlayer){CompleteEntry();return;}
                    details=record;nameFromGoogle=GooglePlayer && !string.IsNullOrWhiteSpace(record.fullName);
                    canRegister=true;checkingProfile=false;
                },RegistrationPaused);
            },RegistrationPaused);
        }
        void RegistrationPaused(long status){
            checkingProfile=canRegister=false;
            entryHint=status==403 || status==503?"New profiles are paused for this release.":"Could not reach registration. Reconnect and try again.";
        }
        void CompleteEntry(){
            if(GooglePlayer){WriteAccess(AccountKey+"guest-profile","");PlayerPrefs.DeleteKey(AccountKey+"finish-profile");}
            RememberChoice();details=new Registration();entryHint=handleFeedback=handleToCheck="";
            Show(Page.Home);if(Joined){if(IsLocal)Sync();else CheckAccess();}
        }
        void Register(){
            if(enteredAge<13){EnterFlow(GooglePlayer);return;}
            string name=(details.fullName??"").Trim(),handle=(details.username??"").Trim();
            if(name.Length==0 || name.Length>80 || !Regex.IsMatch(name,@"\p{L}") || Regex.IsMatch(name,@"[\p{C}<>]")){entryHint="Enter your full name using up to 80 characters.";return;}
            if(!Regex.IsMatch(handle,"^[A-Za-z][A-Za-z0-9_]{2,19}$")){entryHint="Use 3–20 letters, numbers or underscores. Start with a letter.";return;}
            var k=GuestKey;
            if(k=="" && !GooglePlayer){
#if UNITY_WEBGL && !UNITY_EDITOR
                k=EchoDeviceSecret();
#else
                var bytes=new byte[32];using(var rng=System.Security.Cryptography.RandomNumberGenerator.Create())rng.GetBytes(bytes);
                k=Hex(bytes);
#endif
                if(string.IsNullOrEmpty(k)){entryHint="Allow private storage on this device to save your guest profile.";return;}
                WriteAccess(AccountKey+"guest-profile",k);
                if(GuestKey!=k){entryHint="Allow storage on this device to keep your guest profile.";return;}
            }
            details.guestKey=k;details.fullName=name;details.username=handle;details.age=enteredAge;entryHint="Saving your player profile…";
            bool guest=!GooglePlayer;
            Call(guest?"registration/guest":"registration/complete","POST",JsonUtility.ToJson(details),(s,r)=>{
                if(guest)GrantGuest(s);
                CompleteEntry();
            },status=>{
                entryHint=status==409?"That username is taken. Choose another.":status==422?"Check your name, username and age.":status==429?"Too many attempts. Try again in a minute.":status==503?"New profiles are currently paused.":"Could not save your profile. Reconnect and try again.";
            });
        }
        void GrantGuest(string s){
            PlayerPrefs.SetInt(AccountKey+"registered-guest",1);
            privateGoogle=true;PlayerPrefs.SetInt(AccountKey+"google-private",1);
            admission=new Admission{active=true,accountAccess=true};Grant(s,JsonUtility.FromJson<Reply>(s).created,false);
        }
        void RegistrationScreen(){
            Panel(225,103,1222,730,Slate,30);
            Text(296,147,872,68,GooglePlayer?"Complete your player profile":"Create your guest profile",56,White);
            if(Button(1167,150,207,59,"PRIVACY",false,26))OpenGamePage(config.publicGame.TrimEnd('/')+"/privacy");
            Text(299,237,1070,63,GooglePlayer?"Choose the name other players will see.":"Choose a username for your heists. Your full name stays private.",32,Grey);
            if(canRegister || checkingProfile && !GooglePlayer){
                if(!nameFromGoogle)InputField(299,325,515,"Full name",details.fullName,"Enter your full name","fullName",canRegister);
                else{Text(299,325,515,45,"Google account",28,Mint);Text(299,375,515,65,details.fullName,35,White);}
                InputField(845,325,526,"Game username",details.username,"Choose a username","username",canRegister);
                Text(299,478,1080,78,checkingProfile?"Connecting to registration…":entryHint!=""?entryHint:handleFeedback!=""?handleFeedback:"Use 3–20 letters, numbers or underscores for your username.",30,entryHint!=""?Gold:Grey);
                if(Button(299,594,1072,84,saveAfterCheck || busy && entryHint!=""?"SAVING…":"SAVE AND CONTINUE",canRegister,36) && canRegister){
                    if(checkingHandle)saveAfterCheck=true;else if(!busy)Register();
                }
            }else{
                Mid(296,362,1080,126,checkingProfile?"Opening your profile…":entryHint,35,Grey);
                if(!checkingProfile && Button(299,594,510,84,"RECHECK CONNECTION",false,31))OpenRegistration();
                if(!checkingProfile && !FinishingProfile && Button(847,594,524,84,"CONTINUE SOLO",true,31)){RememberChoice();Show(Page.Home);}
            }
            if(!busy && !FinishingProfile && Button(299,718,218,65,"BACK",false,28))Show(NeedChoice?Page.Welcome:Page.Home);
        }
        void FormAnswer(string action,string value){
            if(string.IsNullOrEmpty(value))return;
            if(page==Page.Age && action=="age"){ageText=value.Trim();entryHint="";return;}
            if(page!=Page.Registration)return;
            switch(action){
                case "fullName":details.fullName=value.Trim();break;
                case "username":
                    details.username=value.Trim();handleFeedback="";
                    handleToCheck=Regex.IsMatch(details.username,"^[A-Za-z][A-Za-z0-9_]{2,19}$")?details.username:"";
                    if(handleToCheck=="")handleFeedback="Start with a letter and use 3–20 characters.";
                    break;
            }
            entryHint="";
        }
    }
}
