using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoHeist.Editor
{
    // Headless Unity can render solid black when it resizes icons on the GPU.
    // Decode the authored silhouette and bake the platform-specific layers on the CPU.
    internal sealed class HeistBrand : IDisposable
    {
        readonly Texture2D face = new Texture2D(2,2,TextureFormat.RGBA32,true);
        public HeistBrand(){
            if(!face.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath,"Runner/Resources/HeistHero.bytes"))))
                throw new BuildFailedException("Missing Echo Heist artwork");
            face.wrapMode=TextureWrapMode.Clamp;face.Apply(true,false);
        }
        public void Dispose()=>UnityEngine.Object.DestroyImmediate(face);
        public void Write(string path,int side,string layer="full"){
            bool alpha=layer=="front" || layer=="mono";
            var img=new Texture2D(side,side,alpha?TextureFormat.RGBA32:TextureFormat.RGB24,false);
            var pixels=new Color32[side*side];
            int seen=0;
            float fill=alpha?.676f:layer=="mask"?.77f:1.04f;
            int mip=Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(face.width/(side*fill),2)),0,face.mipmapCount-1);
            for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                float u=(x+.5f)/side-.5f,v=(y+.5f)/side-.5f;
                float q=u/fill+.49f,r=v/fill+.49f;
                var c=q>0 && q<1 && r>0 && r<1?face.GetPixelBilinear(q,r,mip):Color.clear;
                if(c.a>.5f && c.maxColorComponent>.15f)seen++;
                if(layer=="mono"){
                    float lum=c.grayscale;
                    c=new Color(1,1,1,c.a*Mathf.SmoothStep(0,1,(lum-.09f)*6));
                }
                if(!alpha){
                    float halo=Mathf.Clamp01(1.04f-2.1f*((u+.12f)*(u+.12f)+(v-.07f)*(v-.07f)));
                    var bg=Color.Lerp(new Color(.022f,.036f,.14f),new Color(.31f,.075f,.66f),halo*halo);
                    if(layer=="launch")bg=new Color(.02353f,.04706f,.12549f);
                    c=layer=="back" || layer=="launch"?bg:Color.Lerp(bg,c,c.a);c.a=1;
                }
                pixels[y*side+x]=c;
            }
            if(layer!="launch" && seen<side*side*.035f)throw new BuildFailedException("Empty launcher art: "+path);
            img.SetPixels32(pixels);img.Apply(false,false);
            File.WriteAllBytes(path,img.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(img);
        }
        static int Width(string path){
            using(var s=File.OpenRead(path)){s.Seek(16,SeekOrigin.Begin);int w=0;for(int i=0;i<4;i++)w=(w<<8)|s.ReadByte();
                if(w<16 || w>2048)throw new BuildFailedException("Invalid icon size: "+path);
                return w;}
        }
        public void Apple(string root){
            string dir=Path.Combine(root,"Unity-iPhone/Images.xcassets/AppIcon.appiconset");
            var files=Directory.GetFiles(dir,"*.png");
            if(files.Length<1)throw new BuildFailedException("No iOS icon set");
            foreach(string p in files) Write(p,Width(p));
            foreach(string p in Directory.GetFiles(root,"LaunchScreen*.png")) Write(p,64,"launch");
            foreach(string p in Directory.GetFiles(root,"LaunchScreen*.storyboard"))
                File.WriteAllText(p,File.ReadAllText(p).Replace("red=\"1\" green=\"1\" blue=\"1\"","red=\"0.02353\" green=\"0.04706\" blue=\"0.12549\""));
        }
        public void Droid(string root){
            int count=0;
            foreach(var dir in Directory.GetDirectories(root,"mipmap-*")){
                string front=Path.Combine(dir,"ic_launcher_foreground.png");
                if(!File.Exists(front))continue;
                int size=Width(front);
                Write(front,size,"front");Write(Path.Combine(dir,"ic_launcher_background.png"),size,"back");
                Write(Path.Combine(dir,"ic_launcher_mono.png"),size,"mono");
                foreach(var name in new[]{"app_icon","app_icon_round"}){
                    string p=Path.Combine(dir,name+".png");if(File.Exists(p))Write(p,Width(p));
                }
                count++;
            }
            if(count==0)throw new BuildFailedException("Missing Android adaptive resources");
            var adaptive=Path.Combine(root,"mipmap-anydpi-v33");
            Directory.CreateDirectory(adaptive);
            foreach(var name in new[]{"app_icon","app_icon_round"}){
                File.WriteAllText(Path.Combine(adaptive,name+".xml"),
                    "<adaptive-icon xmlns:android=\"http://schemas.android.com/apk/res/android\"><background android:drawable=\"@mipmap/ic_launcher_background\"/><foreground android:drawable=\"@mipmap/ic_launcher_foreground\"/><monochrome android:drawable=\"@mipmap/ic_launcher_mono\"/></adaptive-icon>");
            }
        }
    }
#if UNITY_ANDROID
    public sealed class HeistLauncher : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder=>999;
        public void OnPostGenerateGradleAndroidProject(string path){
            if(PlayerSettings.productName!="Echo Heist")return;
            {
                string file=Path.Combine(path,"src/main/AndroidManifest.xml");
                var document=new System.Xml.XmlDocument();document.Load(file);
                var activity=document.SelectSingleNode("/manifest/application/activity[intent-filter/action[@*[local-name()='name']='android.intent.action.MAIN']]");
                if(activity==null)throw new BuildFailedException("Echo Heist launcher activity missing");
                const string androidNs="http://schemas.android.com/apk/res/android";
                if(activity.SelectSingleNode("intent-filter/data[@*[local-name()='scheme']='echoheist']")==null){
                    var filter=document.CreateElement("intent-filter");
                    foreach(string value in new[]{"android.intent.action.VIEW","android.intent.category.DEFAULT","android.intent.category.BROWSABLE"}){
                        var element=document.CreateElement(value.EndsWith(".VIEW")?"action":"category");
                        element.SetAttribute("name",androidNs,value);filter.AppendChild(element);
                    }
                    var data=document.CreateElement("data");
                    data.SetAttribute("scheme",androidNs,"echoheist");data.SetAttribute("host",androidNs,"signin");
                    data.SetAttribute("path",androidNs,"/complete");filter.AppendChild(data);activity.AppendChild(filter);document.Save(file);
                }
                if(!document.OuterXml.Contains("android.permission.VIBRATE")){
                    var permission=document.CreateElement("uses-permission");
                    permission.SetAttribute("name","http://schemas.android.com/apk/res/android","android.permission.VIBRATE");
                    document.DocumentElement.PrependChild(permission);document.Save(file);
                }
            }
            string java=File.ReadAllText(Path.Combine(Application.dataPath,"EchoHeist/Editor/CrewDevice.java.txt"));
            var gameId=Environment.GetEnvironmentVariable("ECHO_PLAY_GAMES_ID");
            if(!string.IsNullOrEmpty(gameId)){
                if(!long.TryParse(gameId,out long id)||id<1)throw new BuildFailedException("Invalid Play Games project number");
                java=java.Replace("// PLAY_GAMES",
                    "host.runOnUiThread(()->{com.google.android.gms.games.PlayGamesSdk.initialize(host);"+
                    "com.google.android.gms.games.PlayGames.getGamesSignInClient(host).isAuthenticated().addOnSuccessListener(auth->{"+
                    "if(auth.isAuthenticated())for(String badge:ids.split(\",\")) com.google.android.gms.games.PlayGames.getAchievementsClient(host).unlock(badge);});});");
                string gradle=Path.Combine(path,"build.gradle");
                if(!File.ReadAllText(gradle).Contains("play-services-games-v2"))
                    File.AppendAllText(gradle,"\ndependencies { implementation 'com.google.android.gms:play-services-games-v2:22.1.0' }\n");
                string manifest=Path.Combine(path,"src/main/AndroidManifest.xml");
                var xml=new System.Xml.XmlDocument();xml.Load(manifest);
                var node=xml.CreateElement("meta-data");
                node.SetAttribute("name","http://schemas.android.com/apk/res/android","com.google.android.gms.games.APP_ID");
                node.SetAttribute("value","http://schemas.android.com/apk/res/android","@string/echo_games_project");
                xml.SelectSingleNode("/manifest/application").AppendChild(node);xml.Save(manifest);
                string folder=Path.Combine(path,"src/main/res/values");Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"echo_games.xml"),"<resources><string name='echo_games_project' translatable='false'>"+id+"</string></resources>");
            }
            string dest=Path.Combine(path,"src/main/java/com/complexsource/echoheist");
            Directory.CreateDirectory(dest);
            File.WriteAllText(Path.Combine(dest,"CrewDevice.java"),java);
            using(var art=new HeistBrand())art.Droid(Path.GetFullPath(Path.Combine(path,"../launcher/src/main/res")));
        }
    }
#endif
    public static class MobileBuild
    {
        private const string DevelopmentId = "com.complexsource.echoheist.prototype";
        private const string Scene = "Assets/EchoHeist/Scenes/ReactorZero.unity";

        [MenuItem("Reactor Zero/Build Android Development APK")]
        public static void AndroidDev()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, DevelopmentId);
            PlayerSettings.Android.useCustomKeystore = false;
            BuildAndroid("Builds/Android/ReactorZero-dev.apk", false);
        }

        public static void AndroidRelease()
        {
            string id = Required("REACTOR_ANDROID_APP_ID");
            string key = Required("REACTOR_ANDROID_KEYSTORE");
            string storePassword = Required("REACTOR_ANDROID_STORE_PASSWORD");
            string alias = Required("REACTOR_ANDROID_ALIAS");
            string keyPassword = Required("REACTOR_ANDROID_KEY_PASSWORD");
            string previousId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            bool customKeystore = PlayerSettings.Android.useCustomKeystore;
            string previousKey = PlayerSettings.Android.keystoreName;
            string previousAlias = PlayerSettings.Android.keyaliasName;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = key;
                PlayerSettings.Android.keystorePass = storePassword;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = keyPassword;
                BuildAndroid("Builds/Android/ReactorZero-release.aab", true);
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId);
                PlayerSettings.Android.useCustomKeystore = customKeystore;
                PlayerSettings.Android.keystoreName = previousKey;
                PlayerSettings.Android.keyaliasName = previousAlias;
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
            }
        }

        private static void BuildAndroid(string path, bool release)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = release;
            Build(BuildTarget.Android, path, release ? BuildOptions.None : BuildOptions.Development);
        }

        [MenuItem("Reactor Zero/Export iOS Xcode Project")]
        public static void IosExport()
        {
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.iOS.appleDeveloperTeamID = "";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            Build(BuildTarget.iOS, "Builds/iOS/Xcode", BuildOptions.None);
        }

        [MenuItem("Reactor Zero/Build Web Player")]
        public static void Web()
        {
            // Static hosts such as GitHub Pages don't offer custom Content-Encoding headers.
            PlayerSettings.WebGL.template = "PROJECT:ReactorZero";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.initialMemorySize = 32;
            PlayerSettings.WebGL.maximumMemorySize = 512;
            Build(BuildTarget.WebGL, "Builds/Web", BuildOptions.None);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Web"));
            File.Copy(Path.Combine(Application.dataPath, "EchoHeist/ReactorIcon.png"),
                Path.Combine(root, "icon.png"), true);
            File.WriteAllText(Path.Combine(root, ".nojekyll"), "");
        }

        private const string HeistScene="Assets/Runner/EchoHeist.unity";

        [MenuItem("Echo Heist/Build Web Player")]
        public static void RunnerWeb() => Heist(BuildTarget.WebGL, "Builds/EchoWeb");
        [MenuItem("Echo Heist/Build Android APK")]
        public static void EchoAndroid() => Heist(BuildTarget.Android,"Builds/EchoHeist/Android/EchoHeist.apk");
        [MenuItem("Echo Heist/Build Android test bundle")]
        public static void EchoTestBundle() => Heist(BuildTarget.Android,"Builds/EchoHeist/AndroidBundle/EchoHeist-test.aab");
        public static void EchoStoreBundle()
        {
            string store=Required("ECHO_ANDROID_KEYSTORE"), alias=Required("ECHO_ANDROID_ALIAS");
            string password=Required("ECHO_ANDROID_STORE_PASSWORD"), keyPassword=Required("ECHO_ANDROID_KEY_PASSWORD");
            if(!Path.IsPathRooted(store) || !File.Exists(store) ||
               string.Equals(Path.GetFileName(store),"debug.keystore",StringComparison.OrdinalIgnoreCase) ||
               string.Equals(alias,"androiddebugkey",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Supply the path and alias of an Android upload key.");
            bool custom=PlayerSettings.Android.useCustomKeystore;
            string previous=PlayerSettings.Android.keystoreName, oldAlias=PlayerSettings.Android.keyaliasName;
            try{
                PlayerSettings.Android.useCustomKeystore=true;
                PlayerSettings.Android.keystoreName=store;
                PlayerSettings.Android.keystorePass=password;
                PlayerSettings.Android.keyaliasName=alias;
                PlayerSettings.Android.keyaliasPass=keyPassword;
                Heist(BuildTarget.Android,"Builds/EchoHeist/AndroidRelease/EchoHeist-release.aab",true);
            }
            finally{
                PlayerSettings.Android.keystorePass=PlayerSettings.Android.keyaliasPass="";
                PlayerSettings.Android.keystoreName=previous;
                PlayerSettings.Android.keyaliasName=oldAlias;
                PlayerSettings.Android.useCustomKeystore=custom;
            }
        }
        [MenuItem("Echo Heist/Export iOS")]
        public static void EchoIos() => Heist(BuildTarget.iOS,"Builds/EchoHeist/iOS/Xcode");
        public static void EchoIosSimulator(){
            var sdk=PlayerSettings.iOS.sdkVersion;
            var arch=PlayerSettings.iOS.simulatorSdkArchitecture;
            try{
                PlayerSettings.iOS.sdkVersion=iOSSdkVersion.SimulatorSDK;
                PlayerSettings.iOS.simulatorSdkArchitecture=AppleMobileArchitectureSimulator.X86_64;
                Heist(BuildTarget.iOS,"Builds/EchoHeist/Simulator/Xcode");
            }finally{
                PlayerSettings.iOS.sdkVersion=sdk;PlayerSettings.iOS.simulatorSdkArchitecture=arch;
            }
        }
        static void Heist(BuildTarget target,string path,bool signedBundle=false)
        {
            string folder=Environment.GetEnvironmentVariable("ECHO_CANDIDATE");
            if(!string.IsNullOrEmpty(folder)){
                if(!System.Text.RegularExpressions.Regex.IsMatch(folder,@"^[A-Za-z0-9_-]{1,64}$"))
                    throw new BuildFailedException("Invalid candidate folder name.");
                path="Builds/Release100/"+folder+"/"+path.Substring("Builds/".Length);
            }
            bool web=target==BuildTarget.WebGL, android=target==BuildTarget.Android;
            var platform=android?NamedBuildTarget.Android:NamedBuildTarget.iOS;
            var orientation=PlayerSettings.defaultInterfaceOrientation;
            var template=PlayerSettings.WebGL.template;
            var memory=PlayerSettings.WebGL.initialMemorySize;
            string id=PlayerSettings.GetApplicationIdentifier(platform), name=PlayerSettings.productName, version=PlayerSettings.bundleVersion;
            var previous=new System.Collections.Generic.Dictionary<PlatformIconKind,PlatformIcon[]>();
            bool splash=PlayerSettings.SplashScreen.show;
            bool outside=PlayerSettings.Android.renderOutsideSafeArea;
            bool portrait=PlayerSettings.allowedAutorotateToPortrait, upside=PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            bool left=PlayerSettings.allowedAutorotateToLandscapeLeft, right=PlayerSettings.allowedAutorotateToLandscapeRight;
            bool wasBundle=EditorUserBuildSettings.buildAppBundle, wasCustom=PlayerSettings.Android.useCustomKeystore;
            int code=PlayerSettings.Android.bundleVersionCode;
            string buildNumber=PlayerSettings.iOS.buildNumber;
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Runner/EchoIcon.png");
            if(!icon) throw new BuildFailedException("Echo Heist icon missing.");
            try
            {
                PlayerSettings.productName="Echo Heist";
                PlayerSettings.bundleVersion="1.0.0";
                // Marketing version starts at 1.0.0. Store build numbers must keep increasing.
                string requested=Environment.GetEnvironmentVariable("ECHO_BUILD_NUMBER") ?? "13";
                if(!int.TryParse(requested,out int sequence) || sequence<13 || sequence>2100000000)
                    throw new BuildFailedException("Invalid ECHO_BUILD_NUMBER. Expected 13 through 2100000000.");
                if(android)PlayerSettings.Android.bundleVersionCode=sequence;
                if(target==BuildTarget.iOS)PlayerSettings.iOS.buildNumber=sequence.ToString();
                PlayerSettings.SplashScreen.show=false;
                if(!web)
                {
                    PlayerSettings.allowedAutorotateToLandscapeLeft=PlayerSettings.allowedAutorotateToLandscapeRight=true;
                    PlayerSettings.allowedAutorotateToPortrait=PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
                    PlayerSettings.SetApplicationIdentifier(platform,"com.complexsource.echoheist");
                    PlayerSettings.SetScriptingBackend(platform,ScriptingImplementation.IL2CPP);
                    foreach(var kind in PlayerSettings.GetSupportedIconKinds(platform))
                    {
                        previous[kind]=PlayerSettings.GetPlatformIcons(platform,kind);
                        var icons=PlayerSettings.GetPlatformIcons(platform,kind);
                        foreach(var slot in icons)
                        {
                            var layers=new Texture2D[slot.minLayerCount];
                            for(int j=0;j<layers.Length;j++)layers[j]=icon;
                            slot.SetTextures(layers);
                        }
                        PlayerSettings.SetPlatformIcons(platform,kind,icons);
                    }
                    if(android)
                    {
                        EditorUserBuildSettings.buildAppBundle=path.EndsWith(".aab",StringComparison.Ordinal);
                        PlayerSettings.Android.useCustomKeystore=signedBundle;
                        PlayerSettings.Android.renderOutsideSafeArea=true;
                        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                    }
                    else
                    {
                        PlayerSettings.iOS.appleEnableAutomaticSigning=false;
                        PlayerSettings.iOS.appleDeveloperTeamID="";
                    }
                }
                else
                {
                    PlayerSettings.WebGL.template="PROJECT:EchoHeist";
                    PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Gzip;
                    PlayerSettings.WebGL.decompressionFallback=true;
                    PlayerSettings.WebGL.nameFilesAsHashes=true;
                    PlayerSettings.WebGL.initialMemorySize=64;
                    PlayerSettings.WebGL.maximumMemorySize=512;
                }
                var simulator=target==BuildTarget.iOS && PlayerSettings.iOS.sdkVersion==iOSSdkVersion.SimulatorSDK;
                Build(target,path,simulator?BuildOptions.Development:BuildOptions.None,HeistScene);
                string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../..",path));
                if(target==BuildTarget.iOS){using(var art=new HeistBrand())art.Apple(root);}
#if UNITY_IOS
                if(target==BuildTarget.iOS){
                    string info=Path.Combine(root,"Info.plist");
                    var plist=new UnityEditor.iOS.Xcode.PlistDocument();plist.ReadFromFile(info);
                    var types=plist.root.values.TryGetValue("CFBundleURLTypes",out var existingTypes)?existingTypes.AsArray():plist.root.CreateArray("CFBundleURLTypes");
                    var callback=types.AddDict();callback.SetString("CFBundleURLName","com.complexsource.echoheist.signin");
                    callback.CreateArray("CFBundleURLSchemes").AddString("echoheist");plist.WriteToFile(info);
                    string project=UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(root);
                    var pbx=new UnityEditor.iOS.Xcode.PBXProject();pbx.ReadFromFile(project);
                    string framework=pbx.GetUnityFrameworkTargetGuid();
                    pbx.AddFrameworkToProject(framework,"GameKit.framework",false);
                    pbx.AddFrameworkToProject(framework,"Security.framework",false);
                    if(Environment.GetEnvironmentVariable("ECHO_GAME_CENTER")=="1")
                        pbx.AddCapability(pbx.GetUnityMainTargetGuid(),UnityEditor.iOS.Xcode.PBXCapabilityType.GameCenter);
                    pbx.WriteToFile(project);
                }
#endif
                if(!web)return;
                string assets=Path.Combine(Application.dataPath,"EchoHeist");
                foreach(string font in new[] { "BarlowCondensed-Bold.ttf", "Barlow-SemiBold.ttf" })
                    File.Copy(Path.Combine(assets,"Resources",font),Path.Combine(root,font),true);
                foreach(string file in new[] { "barlow-OFL.txt", "barlowcondensed-OFL.txt" })
                    File.Copy(Path.Combine(assets,file),Path.Combine(root,file),true);
                using(var art=new HeistBrand()){
                    art.Write(Path.Combine(root,"icon.png"),512);
                    art.Write(Path.Combine(root,"maskable.png"),512,"mask");
                }
                foreach(string file in Directory.GetFiles(Path.Combine(Application.dataPath,"../../web/runner")))
                    File.Copy(file,Path.Combine(root,Path.GetFileName(file)),true);
            }
            finally
            {
                if(!web)
                {
                    foreach(var pair in previous)PlayerSettings.SetPlatformIcons(platform,pair.Key,pair.Value);
                    PlayerSettings.SetApplicationIdentifier(platform,id);
                    PlayerSettings.allowedAutorotateToPortrait=portrait;PlayerSettings.allowedAutorotateToPortraitUpsideDown=upside;
                    PlayerSettings.allowedAutorotateToLandscapeLeft=left;PlayerSettings.allowedAutorotateToLandscapeRight=right;
                }
                PlayerSettings.SplashScreen.show=splash;
                if(android){
                    PlayerSettings.Android.renderOutsideSafeArea=outside;
                    PlayerSettings.Android.bundleVersionCode=code;
                    PlayerSettings.Android.useCustomKeystore=wasCustom;
                    EditorUserBuildSettings.buildAppBundle=wasBundle;
                }
                if(target==BuildTarget.iOS)PlayerSettings.iOS.buildNumber=buildNumber;
                PlayerSettings.productName=name;PlayerSettings.bundleVersion=version;
                PlayerSettings.defaultInterfaceOrientation=orientation;
                PlayerSettings.WebGL.template=template;
                PlayerSettings.WebGL.initialMemorySize=memory;
            }
        }

        private static string Required(string name) =>
            Environment.GetEnvironmentVariable(name) ??
                throw new BuildFailedException($"Set {name} in the build environment.");

        private static void Build(BuildTarget target, string relativePath, BuildOptions flags, string scene = Scene)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                throw new BuildFailedException($"Install Unity {Application.unityVersion} support for {target}.");
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException($"Switch to {target} before building. Batch runs must pass -buildTarget.");
            // The archived prototype must never overwrite the installed Echo Heist app.
            if (scene == Scene)
            {
                PlayerSettings.productName = "Reactor Zero";
                PlayerSettings.bundleVersion = "0.2.0";
                if (target == BuildTarget.iOS)
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, DevelopmentId);
            }
            PlayerSettings.defaultInterfaceOrientation = scene == Scene ? UIOrientation.Portrait : target == BuildTarget.WebGL ? UIOrientation.LandscapeLeft : UIOrientation.AutoRotation;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scene }, target = target, locationPathName = path, options = flags,
                extraScriptingDefines = scene==HeistScene && Environment.GetEnvironmentVariable("ECHO_HOSTED")=="1"
                    ? new[] { "ECHO_HOSTED" } : System.Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"{target} failed with {report.summary.totalErrors} errors.");
            string artifact = target == BuildTarget.iOS
                ? Path.Combine(path, "Unity-iPhone.xcodeproj", "project.pbxproj")
                : target == BuildTarget.WebGL ? Path.Combine(path, "index.html") : path;
            if (!File.Exists(artifact))
                throw new BuildFailedException($"{target} reported success but did not write {artifact}.");
            Debug.Log($"{target} succeeded at {path} ({report.summary.totalSize} bytes).");
        }
    }
}
